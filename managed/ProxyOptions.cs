using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

internal sealed class ProxyOptions
{
    internal int Port = 17777;
    internal string Protocol = "socks5";
    internal string Username = "";
    internal string PasswordProtected = "";
    internal string Label => Protocol == "http" ? "HTTP CONNECT" : "SOCKS5";

    internal void Validate(string password, bool chinese = true)
    {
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