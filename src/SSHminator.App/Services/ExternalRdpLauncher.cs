using System.Diagnostics;
using System.IO;
using System.Text;
using SSHminator.Core.Models;

namespace SSHminator.App.Services;

public static class ExternalRdpLauncher
{
    public static void Launch(ConnectionEntry entry, string password)
    {
        var fullHost = entry.Port == 3389 ? entry.Host : $"{entry.Host}:{entry.Port}";
        var fullUser = string.IsNullOrWhiteSpace(entry.Domain)
            ? entry.Username
            : $"{entry.Domain}\\{entry.Username}";

        // Temporarily register credentials so mstsc connects without prompting twice
        if (!string.IsNullOrEmpty(entry.Username) && !string.IsNullOrEmpty(password))
        {
            try
            {
                var cmdKeyTarget = $"TERMSRV/{entry.Host}";
                var psi = new ProcessStartInfo
                {
                    FileName = "cmdkey.exe",
                    Arguments = $"/generic:{cmdKeyTarget} /user:\"{fullUser}\" /pass:\"{password}\"",
                    CreateNoWindow = true,
                    UseShellExecute = false
                };
                using var p = Process.Start(psi);
                p?.WaitForExit(3000);
            }
            catch
            {
                // Proceed even if cmdkey fails; mstsc will prompt interactively
            }
        }

        var rdpFile = Path.Combine(Path.GetTempPath(), $"sshminator-{Guid.NewGuid():N}.rdp");
        var sb = new StringBuilder();
        sb.AppendLine($"full address:s:{fullHost}");
        sb.AppendLine($"username:s:{fullUser}");
        sb.AppendLine("screen mode id:i:2");
        sb.AppendLine("session bpp:i:32");
        sb.AppendLine("smart sizing:i:" + (entry.RdpSmartSizing ? "1" : "0"));
        sb.AppendLine("redirectclipboard:i:" + (entry.RdpRedirectClipboard ? "1" : "0"));
        sb.AppendLine("authentication level:i:" + (entry.RdpIgnoreCertWarnings ? "0" : "2"));
        sb.AppendLine("enablecredsspsupport:i:1");
        sb.AppendLine("prompt for credentials:i:0");

        File.WriteAllText(rdpFile, sb.ToString(), Encoding.UTF8);

        Process.Start(new ProcessStartInfo
        {
            FileName = "mstsc.exe",
            Arguments = $"\"{rdpFile}\"",
            UseShellExecute = true
        });

        // Cleanup temporary .rdp file after mstsc reads it
        _ = Task.Run(async () =>
        {
            await Task.Delay(TimeSpan.FromSeconds(10));
            try { if (File.Exists(rdpFile)) File.Delete(rdpFile); } catch { }
        });
    }
}
