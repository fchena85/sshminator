using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SSHminator.Desktop.Services;

public sealed class UnixShellSession : IDisposable
{
    private Process? _process;
    private CancellationTokenSource? _cts;
    private bool _disposed;

    public event Action<string>? DataReceived;
    public event Action<int?>? Exited;

    public bool IsRunning => _process is not null && !_process.HasExited;

    public static string DetectDefaultShell()
    {
        var envShell = Environment.GetEnvironmentVariable("SHELL");
        if (!string.IsNullOrWhiteSpace(envShell) && File.Exists(envShell))
            return envShell;

        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX) && File.Exists("/bin/zsh"))
            return "/bin/zsh";
        if (File.Exists("/bin/bash"))
            return "/bin/bash";
        return "/bin/sh";
    }

    public Task StartAsync(string? initialCommands = null, string? workingDirectory = null)
    {
        Stop();

        var shell = DetectDefaultShell();
        var hasPython3 = FindInPath("python3") is not null;

        ProcessStartInfo psi;
        if (hasPython3)
        {
            // Spawn via python3 pty so interactive shells/prompts and colors work cleanly
            psi = new ProcessStartInfo("python3")
            {
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            psi.ArgumentList.Add("-u");
            psi.ArgumentList.Add("-c");
            psi.ArgumentList.Add($"import pty; pty.spawn(['{shell}', '-i'])");
        }
        else
        {
            psi = new ProcessStartInfo(shell)
            {
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            psi.ArgumentList.Add("-i");
        }

        if (!string.IsNullOrWhiteSpace(workingDirectory) && Directory.Exists(workingDirectory))
            psi.WorkingDirectory = workingDirectory;
        else
            psi.WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        psi.Environment["TERM"] = "xterm-256color";

        _process = new Process { StartInfo = psi, EnableRaisingEvents = true };
        _process.Exited += (_, _) =>
        {
            int? code = null;
            try { code = _process?.ExitCode; } catch { }
            Exited?.Invoke(code);
        };

        _process.Start();
        _cts = new CancellationTokenSource();
        var token = _cts.Token;

        _ = Task.Run(() => ReadStreamLoop(_process.StandardOutput, token), token);
        _ = Task.Run(() => ReadStreamLoop(_process.StandardError, token), token);

        if (!string.IsNullOrWhiteSpace(initialCommands))
        {
            _ = Task.Run(async () =>
            {
                await Task.Delay(350, token);
                SendStartupCommands(initialCommands);
            }, token);
        }

        return Task.CompletedTask;
    }

    public void SendStartupCommands(string commands)
    {
        if (string.IsNullOrWhiteSpace(commands)) return;
        var lines = commands.Replace("\r\n", "\n").Split('\n');
        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            Send(line + "\n");
        }
    }

    public void Send(string text)
    {
        if (_disposed || _process is null || _process.HasExited) return;
        try
        {
            _process.StandardInput.Write(text);
            _process.StandardInput.Flush();
        }
        catch
        {
            // Ignore broken pipe on exit
        }
    }

    private async Task ReadStreamLoop(StreamReader reader, CancellationToken token)
    {
        var buffer = new char[4096];
        try
        {
            while (!token.IsCancellationRequested)
            {
                var read = await reader.ReadAsync(buffer, 0, buffer.Length);
                if (read <= 0) break;
                DataReceived?.Invoke(new string(buffer, 0, read));
            }
        }
        catch
        {
            // Stream closed
        }
    }

    public void Stop()
    {
        try { _cts?.Cancel(); } catch { }
        if (_process is not null)
        {
            try
            {
                if (!_process.HasExited)
                    _process.Kill(entireProcessTree: true);
            }
            catch { }
            _process.Dispose();
            _process = null;
        }
        _cts?.Dispose();
        _cts = null;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
    }

    private static string? FindInPath(string exe)
    {
        var pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(pathEnv)) return null;
        foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var full = Path.Combine(dir, exe);
            if (File.Exists(full)) return full;
        }
        return null;
    }
}
