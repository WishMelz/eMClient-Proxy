using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

internal static class HttpTunnel
{
    internal static async Task Connect(NetworkStream stream, string host, int port, string user, string password, CancellationToken token)
    {
        if (port < 1 || port > 65535) throw new IOException("Invalid destination port.");
        string authority;
        if (IPAddress.TryParse(host, out var ip))
        {
            if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
            if (ip.AddressFamily == AddressFamily.InterNetworkV6 && ip.ScopeId != 0) throw new IOException("Scoped IPv6 cannot use HTTP CONNECT.");
            authority = ip.AddressFamily == AddressFamily.InterNetworkV6 ? "[" + ip + "]" : ip.ToString();
        }
        else
        {
            authority = new IdnMapping().GetAscii(host);
            if (Uri.CheckHostName(authority) != UriHostNameType.Dns) throw new IOException("Invalid destination hostname.");
        }
        authority += ":" + port.ToString(CultureInfo.InvariantCulture);
        string headers = "CONNECT " + authority + " HTTP/1.1\r\nHost: " + authority + "\r\n";
        if (user.Length != 0)
        {
            var credentials = Encoding.UTF8.GetBytes(user + ":" + password);
            try { headers += "Proxy-Authorization: Basic " + Convert.ToBase64String(credentials) + "\r\n"; }
            finally { Array.Clear(credentials, 0, credentials.Length); }
        }
        var request = Encoding.ASCII.GetBytes(headers + "\r\n");
        try { await stream.WriteAsync(request, token).ConfigureAwait(false); }
        finally { Array.Clear(request, 0, request.Length); }

        // Leave any mail greeting following the headers in the stream.
        var response = new byte[16384];
        uint tail = 0;
        for (int index = 0; index < response.Length; index++)
        {
            await stream.ReadExactlyAsync(response.AsMemory(index, 1), token).ConfigureAwait(false);
            tail = (tail << 8) | response[index];
            if (tail != 0x0d0a0d0a) continue;
            string status = Encoding.ASCII.GetString(response, 0, Array.IndexOf(response, (byte)13, 0, index + 1));
            if (status.Length < 12 || !(status.StartsWith("HTTP/1.1 ", StringComparison.Ordinal) || status.StartsWith("HTTP/1.0 ", StringComparison.Ordinal)) ||
                (status.Length > 12 && status[12] != ' ') || !int.TryParse(status.AsSpan(9, 3), NumberStyles.None, CultureInfo.InvariantCulture, out int code))
                throw new IOException("Invalid HTTP CONNECT response.");
            if (code == 407) throw new IOException("HTTP proxy authentication required or rejected (407).");
            if (code < 200 || code >= 300) throw new IOException("HTTP CONNECT rejected (" + code + ").");
            return;
        }
        throw new IOException("HTTP CONNECT response headers exceed 16 KiB.");
    }
}