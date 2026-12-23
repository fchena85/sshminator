using System.Text;
using Renci.SshNet;
using Renci.SshNet.Sftp;
using SSHminator.Core.Models;

namespace SSHminator.Core.SSH;

public sealed class SftpItemInfo
{
    public string Name { get; set; } = string.Empty;
    public string FullPath { get; set; } = string.Empty;
    public bool IsDirectory { get; set; }
    public long Size { get; set; }
    public DateTime LastWriteTime { get; set; }

    public string SizeLabel => IsDirectory ? "Carpeta" : FormatSize(Size);
    public string DateLabel => LastWriteTime.ToString("dd/MM/yyyy HH:mm");
    public string Icon => IsDirectory
        ? "📁"
        : Security.CertificateInspector.IsCertificateFileName(Name) ? "🔐" : "📄";

    public static string FormatSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:0.0} KB";
        if (bytes < 1024 * 1024 * 1024) return $"{bytes / (1024.0 * 1024):0.0} MB";
        return $"{bytes / (1024.0 * 1024 * 1024):0.00} GB";
    }
}

public sealed class SftpSessionService : IDisposable
{
    private SftpClient? _client;
    private bool _disposed;

    public bool IsConnected => _client is { IsConnected: true };
    public string CurrentDirectory { get; private set; } = "/";

    public async Task ConnectAsync(ConnectionEntry entry, string password, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Disconnect();

        await Task.Run(() =>
        {
            var authMethods = new List<AuthenticationMethod>
            {
                new PasswordAuthenticationMethod(entry.Username, password ?? string.Empty)
            };

            var kbdInteractive = new KeyboardInteractiveAuthenticationMethod(entry.Username);
            kbdInteractive.AuthenticationPrompt += (_, args) =>
            {
                foreach (var prompt in args.Prompts)
                {
                    if (prompt.Request.Contains("password", StringComparison.OrdinalIgnoreCase) ||
                        prompt.Request.Contains("contraseña", StringComparison.OrdinalIgnoreCase))
                    {
                        prompt.Response = password ?? string.Empty;
                    }
                }
            };
            authMethods.Add(kbdInteractive);

            var info = new ConnectionInfo(entry.Host, entry.Port, entry.Username, authMethods.ToArray())
            {
                Timeout = TimeSpan.FromSeconds(15),
                Encoding = Encoding.UTF8
            };

            var client = new SftpClient(info)
            {
                OperationTimeout = TimeSpan.FromSeconds(30),
                KeepAliveInterval = TimeSpan.FromSeconds(30)
            };

            cancellationToken.ThrowIfCancellationRequested();
            client.Connect();

            if (!client.IsConnected)
                throw new InvalidOperationException("No se pudo iniciar la sesión SFTP.");

            CurrentDirectory = string.IsNullOrEmpty(client.WorkingDirectory) ? "/" : client.WorkingDirectory;
            _client = client;
        }, cancellationToken);
    }

    public async Task<IReadOnlyList<SftpItemInfo>> ListDirectoryAsync(string? path = null)
    {
        var client = EnsureConnected();
        var target = string.IsNullOrWhiteSpace(path) ? CurrentDirectory : path;

        return await Task.Run(() =>
        {
            var raw = client.ListDirectory(target);
            CurrentDirectory = target;

            return raw
                .Where(f => f.Name != "." && f.Name != "..")
                .Select(f => new SftpItemInfo
                {
                    Name = f.Name,
                    FullPath = f.FullName,
                    IsDirectory = f.IsDirectory,
                    Size = f.Length,
                    LastWriteTime = f.LastWriteTime
                })
                .OrderByDescending(f => f.IsDirectory)
                .ThenBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        });
    }

    public async Task<byte[]> ReadAllBytesAsync(string remotePath)
    {
        var client = EnsureConnected();
        return await Task.Run(() =>
        {
            using var ms = new MemoryStream();
            client.DownloadFile(remotePath, ms);
            return ms.ToArray();
        });
    }

    public async Task WriteAllBytesAsync(string remotePath, byte[] data)
    {
        var client = EnsureConnected();
        await Task.Run(() =>
        {
            using var ms = new MemoryStream(data);
            client.UploadFile(ms, remotePath, canOverride: true);
        });
    }

    public async Task DownloadFileAsync(
        string remotePath,
        string localPath,
        long knownSize = -1,
        Action<int, ulong, long>? progressCallback = null)
    {
        var client = EnsureConnected();
        await Task.Run(() =>
        {
            long total = knownSize >= 0 ? knownSize : client.GetAttributes(remotePath).Size;
            int lastPct = -1;
            using var fs = File.Create(localPath);
            client.DownloadFile(remotePath, fs, downloaded =>
            {
                if (progressCallback == null) return;
                int pct = total > 0 ? (int)Math.Clamp(downloaded * 100UL / (ulong)total, 0UL, 100UL) : 100;
                if (pct != lastPct)
                {
                    lastPct = pct;
                    progressCallback(pct, downloaded, total);
                }
            });
            progressCallback?.Invoke(100, (ulong)Math.Max(0, total), total);
        });
    }

    public async Task UploadFileAsync(
        string localPath,
        string remotePath,
        Action<int, ulong, long>? progressCallback = null)
    {
        var client = EnsureConnected();
        await Task.Run(() =>
        {
            long total = new FileInfo(localPath).Length;
            int lastPct = -1;
            using var fs = File.OpenRead(localPath);
            client.UploadFile(fs, remotePath, canOverride: true, uploaded =>
            {
                if (progressCallback == null) return;
                int pct = total > 0 ? (int)Math.Clamp(uploaded * 100UL / (ulong)total, 0UL, 100UL) : 100;
                if (pct != lastPct)
                {
                    lastPct = pct;
                    progressCallback(pct, uploaded, total);
                }
            });
            progressCallback?.Invoke(100, (ulong)Math.Max(0, total), total);
        });
    }

    public async Task CreateDirectoryAsync(string remotePath)
    {
        var client = EnsureConnected();
        await Task.Run(() => client.CreateDirectory(remotePath));
    }

    public async Task RenameAsync(string oldPath, string newPath)
    {
        var client = EnsureConnected();
        await Task.Run(() => client.RenameFile(oldPath, newPath));
    }

    public async Task DeleteAsync(string remotePath, bool isDirectory)
    {
        var client = EnsureConnected();
        await Task.Run(() =>
        {
            if (isDirectory)
                DeleteDirectoryRecursive(client, remotePath);
            else
                client.DeleteFile(remotePath);
        });
    }

    private static void DeleteDirectoryRecursive(SftpClient client, string path)
    {
        foreach (ISftpFile entry in client.ListDirectory(path))
        {
            if (entry.Name is "." or "..") continue;
            if (entry.IsDirectory)
                DeleteDirectoryRecursive(client, entry.FullName);
            else
                entry.Delete();
        }
        client.DeleteDirectory(path);
    }

    public static string CombineUnixPath(string baseDir, string name)
    {
        if (string.IsNullOrEmpty(baseDir) || baseDir == "/")
            return "/" + name.TrimStart('/');
        return baseDir.TrimEnd('/') + "/" + name.TrimStart('/');
    }

    public static string GetParentUnixPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || path == "/") return "/";
        var trimmed = path.TrimEnd('/');
        var idx = trimmed.LastIndexOf('/');
        return idx <= 0 ? "/" : trimmed[..idx];
    }

    private SftpClient EnsureConnected()
    {
        if (_client is not { IsConnected: true })
            throw new InvalidOperationException("La conexión SFTP no está activa.");
        return _client;
    }

    public void Disconnect()
    {
        var old = Interlocked.Exchange(ref _client, null);
        if (old == null) return;
        try { if (old.IsConnected) old.Disconnect(); } catch { }
        try { old.Dispose(); } catch { }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Disconnect();
    }
}
