using System;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;

internal sealed class ProxyOptions
{
    internal const string DefaultHost = "127.0.0.1";
    internal const int DefaultPort = 7890;
    internal string Host = DefaultHost;
    internal int Port = DefaultPort;
    internal string Protocol = "socks5";
    internal string Username = "";
    internal string PasswordProtected = "";
    internal string Label => Protocol == "http" ? "HTTP CONNECT" : "SOCKS5";

    internal string Endpoint => (Host.IndexOf(':') >= 0 ? "[" + Host + "]" : Host) + ":" + Port;

    private void ValidateHost(bool chinese)
    {
        string host = Host.Trim();
        if (host.StartsWith("[", StringComparison.Ordinal) && host.EndsWith("]", StringComparison.Ordinal) &&
            IPAddress.TryParse(host, out var bracketed) && bracketed.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
            host = host.Substring(1, host.Length - 2);
        if (host.IndexOfAny(new[] {'/', '\\', '?', '#', '@', '[', ']', ' ', '\t', '\r', '\n', '\0'}) >= 0 ||
            (!IPAddress.TryParse(host, out _) && (host.IndexOf(':') >= 0 || Uri.CheckHostName(host) != UriHostNameType.Dns)))
            throw new IOException(chinese ? "请输入有效的代理主机名或 IP 地址，端口请单独填写。" : "Enter a valid proxy hostname or IP address. Enter the port separately.");
        Host = host;
    }

    internal void Validate(string password, bool chinese = true)
    {
        ValidateHost(chinese);
        if (Port < 1 || Port > 65535) throw new IOException(chinese ? "代理端口必须在 1 到 65535 之间。" : "Proxy port must be between 1 and 65535.");
        if (Protocol != "http" && Protocol != "socks5") throw new IOException(chinese ? "代理协议必须是 SOCKS5 或 HTTP CONNECT。" : "Select SOCKS5 or HTTP CONNECT.");
        if (Username.IndexOfAny(new[] {'\r', '\n', '\0'}) >= 0 || (Protocol == "http" && Username.Contains(":")))
            throw new IOException(chinese ? "代理账号含有此协议不支持的字符。" : "The proxy username contains characters unsupported by this protocol.");
        if ((Username.Length == 0) != (password.Length == 0)) throw new IOException(chinese ? "请同时填写代理账号和密码，或将两项留空。" : "Enter both a proxy username and password, or leave both blank.");
        int limit = Protocol == "http" ? 1024 : 255;
        if (Encoding.UTF8.GetByteCount(Username) > limit || Encoding.UTF8.GetByteCount(password) > limit)
            throw new IOException(chinese ? "代理账号或密码超过所选协议支持的长度。" : "The proxy username or password is too long for this protocol.");
    }

    internal string ReadPassword(bool chinese = true)
    {
        if (PasswordProtected.Length == 0) return "";
        byte[] bytes = null;
        try
        {
            bytes = ProtectedData.Unprotect(Convert.FromBase64String(PasswordProtected), null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(bytes);
        }
        catch (Exception ex) when (ex is CryptographicException || ex is FormatException)
        { throw new IOException(chinese ? "无法解密代理密码，请在当前 Windows 账号下重新保存。" : "Could not decrypt the proxy password. Save it again under the current Windows account."); }
        finally { if (bytes != null) Array.Clear(bytes, 0, bytes.Length); }
    }

    internal void SetPassword(string password)
    {
        if (password.Length == 0) { PasswordProtected = ""; return; }
        var bytes = Encoding.UTF8.GetBytes(password);
        try { PasswordProtected = Convert.ToBase64String(ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser)); }
        finally { Array.Clear(bytes, 0, bytes.Length); }
    }
}