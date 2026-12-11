using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

internal static class MailProxy
{
    internal static string ConfigPath => Path.Combine(AppContext.BaseDirectory, "MailClient.proxy.json");

    private static ProxyOptions ReadOptions()
    {
        using var file = new FileStream(ConfigPath, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        if (file.Length > 4096)
            throw new IOException("MailClient.proxy.json exceeds 4096 bytes.");
        using var data = new StreamReader(file, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        using var json = JsonDocument.Parse(data.ReadToEnd());
        if (json.RootElement.ValueKind != JsonValueKind.Object ||
            !json.RootElement.TryGetProperty("port", out var value) || value.ValueKind != JsonValueKind.Number ||
            !value.TryGetInt32(out int port) || port < 1 || port > 65535)
            throw new IOException("MailClient.proxy.json must contain an integer port between 1 and 65535.");
        var root = json.RootElement;
        return new ProxyOptions
        {
            Host = ReadString(root, "host", ProxyOptions.DefaultHost), Port = port, Protocol = ReadString(root, "protocol", "socks5"),
            Username = ReadString(root, "username", ""), PasswordProtected = ReadString(root, "passwordProtected", "")
        };
    }

    private static string ReadString(JsonElement root, string name, string fallback)
    {
        if (!root.TryGetProperty(name, out var property)) return fallback;
        if (property.ValueKind != JsonValueKind.String) throw new IOException("Invalid proxy setting: " + name);
        return property.GetString();
    }

    internal static string Describe()
    {
        var options = ReadOptions();
        options.Validate(options.ReadPassword());
        return options.Label + " endpoint " + options.Endpoint;
    }

    internal static bool IsLocal(string host) => host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
        host.Equals("localhost.", StringComparison.OrdinalIgnoreCase) ||
        (IPAddress.TryParse(host, out var ip) && IPAddress.IsLoopback(ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip));

    internal static TimeSpan TimeoutFor(int milliseconds) => milliseconds > 0
        ? TimeSpan.FromMilliseconds(milliseconds) : Timeout.InfiniteTimeSpan;

    internal static async Task<TcpClient> Connect(string protocol, string host, int port, TimeSpan timeout, CancellationToken token)
    {
        if (timeout == TimeSpan.Zero || timeout == Timeout.InfiniteTimeSpan)
            timeout = TimeSpan.FromSeconds(30);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(timeout);
        TcpClient client = null;
        ProxyOptions options = null;
        bool configValid = false;
        try
        {
            deadline.Token.ThrowIfCancellationRequested();
            options = ReadOptions();
            string password = options.ReadPassword();
            options.Validate(password);
            configValid = true;
            StartupHook.Log("[CONFIG][OK] " + options.Label + " endpoint " + options.Endpoint);
            client = new TcpClient() { LingerState = new LingerOption(true, 0) };
            await client.ConnectAsync(options.Host, options.Port, deadline.Token).ConfigureAwait(false);
            if (options.Protocol == "http")
                await HttpTunnel.Connect(client.GetStream(), host, port, options.Username, password, deadline.Token).ConfigureAwait(false);
            else
                await SocksConnect(client.GetStream(), host, port, options.Username, password, deadline.Token).ConfigureAwait(false);
            StartupHook.Log("[" + protocol + "][OK] " + options.Label + " " + options.Port + " connected " + host + ":" + port + " via " + options.Endpoint);
            return client;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            client?.Dispose();
            throw new OperationCanceledException(token);
        }
        catch (Exception e)
        {
            client?.Dispose();
            string description = e is OperationCanceledException ? "connection or handshake timed out" : e is JsonException ? "invalid proxy configuration JSON" : e.Message;
            string message = (options == null ? "Proxy configuration" : options.Label + " " + options.Endpoint) +
                " failed for " + host + ":" + port + " (" + description + ")";
            if (!configValid) StartupHook.Log("[CONFIG][FAIL] " + description);
            StartupHook.Log("[" + protocol + "][FAIL] " + message);
            throw new IOException(message);
        }
    }

    private static async Task SocksConnect(NetworkStream stream, string host, int port, string user, string password, CancellationToken token)
    {
        byte method = user.Length == 0 ? (byte)0 : (byte)2;
        await stream.WriteAsync(new byte[] { 5, 1, method }, token).ConfigureAwait(false);
        var response = new byte[4];
        await stream.ReadExactlyAsync(response.AsMemory(0, 2), token).ConfigureAwait(false);
        if (response[0] != 5 || response[1] != method)
            throw new IOException(method == 0 ? "Proxy did not accept SOCKS5 without authentication." : "Proxy did not accept SOCKS5 username/password authentication.");
        if (method == 2)
        {
            var username = Encoding.UTF8.GetBytes(user);
            var auth = new byte[3 + username.Length + Encoding.UTF8.GetByteCount(password)];
            auth[0] = 1;
            auth[1] = (byte)username.Length;
            username.CopyTo(auth, 2);
            auth[2 + username.Length] = (byte)(auth.Length - 3 - username.Length);
            Encoding.UTF8.GetBytes(password, 0, password.Length, auth, 3 + username.Length);
            try { await stream.WriteAsync(auth, token).ConfigureAwait(false); }
            finally { Array.Clear(auth, 0, auth.Length); }
            await stream.ReadExactlyAsync(response.AsMemory(0, 2), token).ConfigureAwait(false);
            if (response[0] != 1 || response[1] != 0) throw new IOException("SOCKS5 proxy authentication failed.");
        }

        byte[] target;
        byte addressType;
        if (IPAddress.TryParse(host, out var ip))
        {
            if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
            target = ip.GetAddressBytes();
            addressType = target.Length == 4 ? (byte)1 : (byte)4;
        }
        else
        {
            var name = Encoding.ASCII.GetBytes(new System.Globalization.IdnMapping().GetAscii(host));
            if (name.Length < 1 || name.Length > 255) throw new IOException("Invalid SOCKS5 hostname length.");
            target = new byte[name.Length + 1];
            target[0] = (byte)name.Length;
            name.CopyTo(target, 1);
            addressType = 3;
        }
        if (port < 1 || port > 65535) throw new IOException("Invalid SOCKS5 destination port.");
        var request = new byte[6 + target.Length];
        request[0] = 5;
        request[1] = 1;
        request[3] = addressType;
        target.CopyTo(request, 4);
        request[^2] = (byte)(port >> 8);
        request[^1] = (byte)port;
        await stream.WriteAsync(request, token).ConfigureAwait(false);
        await stream.ReadExactlyAsync(response, token).ConfigureAwait(false);
        if (response[0] != 5 || response[2] != 0) throw new IOException("Invalid SOCKS5 reply.");
        if (response[1] != 0) throw new IOException("SOCKS5 CONNECT rejected (status " + response[1] + ").");
        int addressLength;
        switch (response[3])
        {
            case 1: addressLength = 4; break;
            case 4: addressLength = 16; break;
            case 3:
                await stream.ReadExactlyAsync(response.AsMemory(0, 1), token).ConfigureAwait(false);
                addressLength = response[0];
                break;
            default: throw new IOException("Unsupported SOCKS5 reply address type.");
        }
        await stream.ReadExactlyAsync(new byte[addressLength + 2], token).ConfigureAwait(false);
    }
}