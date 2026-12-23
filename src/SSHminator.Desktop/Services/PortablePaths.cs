using System;
using System.IO;
using System.Runtime.InteropServices;

namespace SSHminator.Desktop.Services;

public static class PortablePaths
{
    public static string GetDataDirectory()
    {
        var baseDir = AppContext.BaseDirectory;
        var portableDir = Path.Combine(baseDir, "data");

        try
        {
            Directory.CreateDirectory(portableDir);
            var probeFile = Path.Combine(portableDir, ".write_test");
            File.WriteAllText(probeFile, "ok");
            File.Delete(probeFile);
            return portableDir;
        }
        catch
        {
            // Fallback for read-only app bundles (e.g. macOS /Applications/SSHminator.app or /usr/local/bin)
            string fallback;
            if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                fallback = Path.Combine(home, "Library", "Application Support", "SSHminator");
            }
            else
            {
                var xdg = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
                var root = string.IsNullOrWhiteSpace(xdg)
                    ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share")
                    : xdg;
                fallback = Path.Combine(root, "SSHminator");
            }

            Directory.CreateDirectory(fallback);
            return fallback;
        }
    }
}
