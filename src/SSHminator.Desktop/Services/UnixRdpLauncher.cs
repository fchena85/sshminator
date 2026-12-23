using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using SSHminator.Core.Models;

namespace SSHminator.Desktop.Services;

public static class UnixRdpLauncher
{
    public static (bool Started, string Message) Launch(ConnectionEntry entry, string? usernameOverride, string? passwordOverride)
    {
        var user = string.IsNullOrWhiteSpace(usernameOverride) ? entry.Username : usernameOverride;
        var password = passwordOverride ?? string.Empty;
        var port = entry.Port > 0 ? entry.Port : 3389;
        var hostTarget = port == 3389 ? entry.Host : $"{entry.Host}:{port}";

        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            var xfreerdp = FindExecutable("xfreerdp3") ?? FindExecutable("xfreerdp");
            if (xfreerdp is not null)
            {
                return StartFreeRdp(xfreerdp, entry.Host, port, user, entry.Domain, password);
            }

            // Generate temporary .rdp file and open with macOS default handler (Windows App / Microsoft Remote Desktop)
            var tempDir = Path.Combine(Path.GetTempPath(), "sshminator-rdp");
            Directory.CreateDirectory(tempDir);
            var rdpPath = Path.Combine(tempDir, $"{SanitizeFileName(entry.Name)}-{Guid.NewGuid():N}.rdp");
            var sb = new StringBuilder();
            sb.AppendLine($"full address:s:{hostTarget}");
            if (!string.IsNullOrWhiteSpace(user))
            {
                var fullUser = string.IsNullOrWhiteSpace(entry.Domain) ? user : $"{entry.Domain}\\{user}";
                sb.AppendLine($"username:s:{fullUser}");
            }
            sb.AppendLine("prompt for credentials:i:1");
            sb.AppendLine("redirectclipboard:i:1");
            sb.AppendLine("autoreconnection enabled:i:1");
            File.WriteAllText(rdpPath, sb.ToString());

            var psi = new ProcessStartInfo("open", $"\"{rdpPath}\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true
            };
            Process.Start(psi);
            return (true, $"Archivo .rdp abierto en macOS para {hostTarget}.");
        }

        // Linux: prefer xfreerdp3, xfreerdp, or remmina
        var linuxFreeRdp = FindExecutable("xfreerdp3") ?? FindExecutable("xfreerdp");
        if (linuxFreeRdp is not null)
        {
            return StartFreeRdp(linuxFreeRdp, entry.Host, port, user, entry.Domain, password);
        }

        var remmina = FindExecutable("remmina");
        if (remmina is not null)
        {
            var userPart = string.IsNullOrWhiteSpace(user) ? "" : Uri.EscapeDataString(user) + "@";
            var uri = $"rdp://{userPart}{entry.Host}:{port}";
            var psi = new ProcessStartInfo(remmina)
            {
                UseShellExecute = false,
                CreateNoWindow = true
            };
            psi.ArgumentList.Add("-c");
            psi.ArgumentList.Add(uri);
            Process.Start(psi);
            return (true, $"Sesión RDP iniciada con Remmina ({hostTarget}).");
        }

        var rdesktop = FindExecutable("rdesktop");
        if (rdesktop is not null)
        {
            var psi = new ProcessStartInfo(rdesktop)
            {
                UseShellExecute = false,
                CreateNoWindow = true
            };
            if (!string.IsNullOrWhiteSpace(user))
            {
                psi.ArgumentList.Add("-u");
                psi.ArgumentList.Add(user);
            }
            if (!string.IsNullOrWhiteSpace(entry.Domain))
            {
                psi.ArgumentList.Add("-d");
                psi.ArgumentList.Add(entry.Domain);
            }
            if (!string.IsNullOrWhiteSpace(password))
            {
                psi.ArgumentList.Add("-p");
                psi.ArgumentList.Add(password);
            }
            psi.ArgumentList.Add(hostTarget);
            Process.Start(psi);
            return (true, $"Sesión RDP iniciada con rdesktop ({hostTarget}).");
        }

        return (false,
            "No se encontró un cliente RDP instalado en el sistema.\n\n" +
            "En Linux instalá FreeRDP o Remmina:\n" +
            "  sudo apt install freerdp2-x11   (o remmina)\n\n" +
            "En macOS instalá 'Windows App' desde la App Store o `brew install freerdp`.");
    }

    private static (bool Started, string Message) StartFreeRdp(
        string binary, string host, int port, string? user, string? domain, string password)
    {
        var psi = new ProcessStartInfo(binary)
        {
            UseShellExecute = false,
            CreateNoWindow = true
        };

        psi.ArgumentList.Add($"/v:{host}:{port}");
        if (!string.IsNullOrWhiteSpace(user))
            psi.ArgumentList.Add($"/u:{user}");
        if (!string.IsNullOrWhiteSpace(domain))
            psi.ArgumentList.Add($"/d:{domain}");
        if (!string.IsNullOrWhiteSpace(password))
            psi.ArgumentList.Add($"/p:{password}");

        psi.ArgumentList.Add("/cert:ignore");
        psi.ArgumentList.Add("+clipboard");
        psi.ArgumentList.Add("/dynamic-resolution");
        psi.ArgumentList.Add($"/t:SSHminator RDP - {host}");

        Process.Start(psi);
        return (true, $"Sesión RDP iniciada con {Path.GetFileName(binary)} ({host}:{port}).");
    }

    private static string? FindExecutable(string name)
    {
        var pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(pathEnv)) return null;

        var dirs = new List<string>(pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries));
        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            dirs.Add("/opt/homebrew/bin");
            dirs.Add("/usr/local/bin");
        }

        foreach (var dir in dirs)
        {
            var full = Path.Combine(dir, name);
            if (File.Exists(full))
                return full;
        }
        return null;
    }

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(name.Length);
        foreach (var ch in name)
        {
            sb.Append(Array.IndexOf(invalid, ch) >= 0 ? '_' : ch);
        }
        return sb.ToString();
    }
}
