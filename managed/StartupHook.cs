using System;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading;
using System.Threading.Tasks;
using HarmonyLib;

public static class StartupHook
{
    private const string Owner = "eMClient.Proxy.Managed";
    private static readonly object LogLock = new object();

    public static void Initialize()
    {
        string app = Environment.ProcessPath;
        if (!string.Equals(Path.GetFileName(app), "MailClient.exe", StringComparison.OrdinalIgnoreCase)) return;
        var version = FileVersionInfo.GetVersionInfo(app);
        if (version.FileMajorPart != 10)
        {
            Log("Inactive: only eM Client 10.x is supported. Detected " + (version.FileVersion ?? "unknown") + ".");
            return;
        }
        try
        {
            // Register the dependency before JIT-compiling the method that uses it.
            string folder = Path.GetDirectoryName(typeof(StartupHook).Assembly.Location);
            AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(folder, "0Harmony.dll"));
            ApplyPatches();
        }
        catch (Exception e)
        {
            Log("Inactive: startup initialization failed. " + e);
        }
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void ApplyPatches()
    {
        var binding = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        Type imap = Assembly.Load("MailClient.Imap.Base").GetType("MailClient.Imap.Base.Connection", true);
        Type common = Assembly.Load("MailClient.Protocols").GetType("MailClient.Protocols.TcpClientUtils", true);
        var imapMethod = imap.GetMethod("CreateTcpClientAsync", binding, null,
            new[] { typeof(string), typeof(int), typeof(TimeSpan), typeof(CancellationToken) }, null);
        var mailMethod = common.GetMethod("CreateTcpClient", binding, null,
            new[] { typeof(string), typeof(int), typeof(int), typeof(CancellationToken) }, null);
        var legacyMethod = common.GetMethod("CreateTcpClientWithTimeout", binding, null,
            new[] { typeof(string), typeof(int), typeof(int) }, null);
        if (imapMethod?.ReturnType != typeof(Task<TcpClient>) || mailMethod?.ReturnType != typeof(TcpClient) ||
            legacyMethod?.ReturnType != typeof(TcpClient))
            throw new InvalidOperationException("Expected mail connection methods were not found.");

        var harmony = new Harmony(Owner);
        try
        {
            harmony.Patch(imapMethod, prefix: Prefix(nameof(ImapConnect)));
            harmony.Patch(mailMethod, prefix: Prefix(nameof(MailConnect)));
            harmony.Patch(legacyMethod, prefix: Prefix(nameof(LegacyConnect)));
        }
        catch
        {
            foreach (var method in new[] { imapMethod, mailMethod, legacyMethod })
            {
                try { harmony.Unpatch(method, HarmonyPatchType.All, Owner); }
                catch (Exception e) { Log("Failed to remove a partial mail patch: " + e.Message); }
            }
            throw;
        }
        Log("Active for IMAP, SMTP, POP3 (3 connection methods). Settings: " + MailProxy.ConfigPath);
        try { Log("[CONFIG][OK] " + MailProxy.Describe()); }
        catch (Exception e) { Log("[CONFIG][FAIL] Invalid proxy config. External mail connections will report an error: " + (e is System.Text.Json.JsonException ? "invalid JSON" : e.Message)); }
    }

    private static HarmonyMethod Prefix(string name) => new HarmonyMethod(typeof(StartupHook).GetMethod(
        name, BindingFlags.Static | BindingFlags.NonPublic));

    private static bool ImapConnect(string __0, int __1, TimeSpan __2, CancellationToken __3, ref Task<TcpClient> __result)
    {
        if (MailProxy.IsLocal(__0)) return true;
        __result = MailProxy.Connect("IMAP", __0, __1, __2, __3);
        return false;
    }

    private static bool MailConnect(string __0, int __1, int __2, CancellationToken __3, ref TcpClient __result)
    {
        if (MailProxy.IsLocal(__0)) return true;
        __result = MailProxy.Connect(CallingProtocol(), __0, __1, MailProxy.TimeoutFor(__2), __3).GetAwaiter().GetResult();
        return false;
    }

    private static bool LegacyConnect(string __0, int __1, int __2, ref TcpClient __result)
    {
        if (MailProxy.IsLocal(__0)) return true;
        __result = MailProxy.Connect(CallingProtocol(), __0, __1, MailProxy.TimeoutFor(__2), CancellationToken.None).GetAwaiter().GetResult();
        return false;
    }

    internal static string CallingProtocol()
    {
        // SMTP and POP3 share both synchronous connection helpers, including when custom ports are used.
        foreach (var frame in new StackTrace().GetFrames())
        {
            var assembly = frame.GetMethod()?.DeclaringType?.Assembly.GetName().Name;
            if (assembly == "MailClient.Protocols.Smtp") return "SMTP";
            if (assembly == "MailClient.Protocols.Pop3") return "POP3";
            if (assembly == "MailClient.Protocols.Imap" || assembly == "MailClient.Imap.Base") return "IMAP";
        }
        return "MAIL";
    }

    internal static void Log(string message)
    {
        try
        {
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "eMClient-Proxy");
            lock (LogLock)
            {
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, "mail-proxy.log");
                if (new FileInfo(path).LengthIfExists() >= 1024 * 1024)
                    File.Move(path, path + ".1", overwrite: true);
                File.AppendAllText(path, DateTimeOffset.Now.ToString("O") + " pid=" + Environment.ProcessId + " " + message.Replace('\r', ' ').Replace('\n', ' ') + Environment.NewLine);
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static long LengthIfExists(this FileInfo file) => file.Exists ? file.Length : 0;
}