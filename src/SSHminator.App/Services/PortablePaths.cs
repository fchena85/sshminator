using System.IO;

namespace SSHminator.App.Services;

public static class PortablePaths
{
    public static string BaseDirectory => AppContext.BaseDirectory;

    public static string DataDirectory { get; } = ResolveDataDirectory();
    public static string WebView2DataDirectory => Path.Combine(DataDirectory, "webview2");
    public static string ErrorLogPath => Path.Combine(DataDirectory, "error.log");
    public static bool IsPortableMode { get; private set; }

    private static string ResolveDataDirectory()
    {
        // Primary portable location: ./data next to SSHminator.exe
        var portableDir = Path.Combine(BaseDirectory, "data");
        try
        {
            Directory.CreateDirectory(portableDir);
            var probe = Path.Combine(portableDir, ".write_test");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            IsPortableMode = true;
            return portableDir;
        }
        catch
        {
            // Fallback when launched from a read-only folder (e.g. Program Files without admin rights)
            var fallback = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SSHminator");
            Directory.CreateDirectory(fallback);
            IsPortableMode = false;
            return fallback;
        }
    }

    public static void LogError(string context, Exception ex)
    {
        try
        {
            var line = $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss}] {context}: {ex}\r\n";
            File.AppendAllText(ErrorLogPath, line);
        }
        catch
        {
            // Best-effort logging
        }
    }
}
