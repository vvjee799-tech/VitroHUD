using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace VitroHUD;

internal static class ClientActivation
{
    internal const string BackgroundArguments = "--disable-background-timer-throttling --disable-renderer-backgrounding --disable-backgrounding-occluded-windows --force-renderer-accessibility";
    internal const string Arguments = "--remote-debugging-address=127.0.0.1 --remote-debugging-port=0 " + BackgroundArguments;
    [ComImport, Guid("2E941141-7F97-4756-BA1D-9DECDE894A3D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IActivationManager
    {
        [PreserveSig] int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string appId, [MarshalAs(UnmanagedType.LPWStr)] string arguments, uint options, out uint processId);
    }
    internal static string? WindowsAppsAppId(string path)
    {
        if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\", StringComparison.Ordinal)) return null;
        var segments = Path.GetFullPath(path).Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
        var appsIndex = Array.FindIndex(segments, s => s.Equals("WindowsApps", StringComparison.OrdinalIgnoreCase));
        if (appsIndex < 0 || appsIndex + 2 >= segments.Length) return null;
        var package = segments[appsIndex + 1];
        var nameEnd = package.IndexOf('_');
        var pubMarker = package.LastIndexOf("__", StringComparison.Ordinal);
        if (nameEnd <= 0 || pubMarker <= nameEnd || pubMarker + 2 >= package.Length) return null;
        var name = package[..nameEnd];
        var publisher = package[(pubMarker + 2)..];
        return name + "_" + publisher + (name.Equals("Claude", StringComparison.OrdinalIgnoreCase) ? "!Claude" : "!App");
    }
    internal static void ThrowIfRunning(string path)
    {
        var processes = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path));
        try
        {
            foreach (var process in processes)
            {
                bool matches;
                try
                {
                    matches = process.MainModule?.FileName is { } modulePath
                        && string.Equals(Path.GetFullPath(modulePath), path, StringComparison.OrdinalIgnoreCase);
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
                {
                    continue;
                }
                if (matches) throw new InvalidOperationException("请先从原客户端菜单退出，再连接后台会话。");
            }
        }
        finally
        {
            foreach (var process in processes) process.Dispose();
        }
    }
    public static uint Start(string path)
    {
        var provider = new[] { "DeepSeek", "Claude", "ChatGPT" }.FirstOrDefault(p => ClientDiscovery.IsExecutable(p, path));
        if (provider == null) throw new InvalidOperationException("程序未识别为支持的客户端主程序。");
        path = Path.GetFullPath(path);
        DiagnosticLog.Write(LogEvent.ClientLaunchRequested, provider, "launch", clientPath: path);
        if (provider == "Claude")
            throw new NotSupportedException("当前 Claude 的后台写入尚未通过验证，请使用前台模式。");
        ThrowIfRunning(path);
        if (path.Contains(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase))
        {
            var appId = WindowsAppsAppId(path) ?? throw new InvalidOperationException("无法识别商店版客户端的应用包标识。");
            var manager = (IActivationManager)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C"))!)!;
            try { Marshal.ThrowExceptionForHR(manager.ActivateApplication(appId, Arguments, 0, out var processId)); DiagnosticLog.Write(LogEvent.ClientLaunched, provider, "launch", clientPath: path); return processId; }
            finally { Marshal.ReleaseComObject(manager); }
        }
        // The original client must outlive this launcher. Inheriting a probe's
        // short-lived stdout/stderr pipes can crash Electron later with EPIPE.
        using var process = Process.Start(new ProcessStartInfo(path, Arguments) { UseShellExecute = true });
        DiagnosticLog.Write(LogEvent.ClientLaunched, provider, "launch", clientPath: path);
        return (uint)(process?.Id ?? 0);
    }
}
