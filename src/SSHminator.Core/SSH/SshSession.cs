using System.Text;
using Renci.SshNet;
using Renci.SshNet.Common;
using SSHminator.Core.Models;
using SSHminator.Core.Services;

namespace SSHminator.Core.SSH;

public enum SessionState
{
    Idle,
    Connecting,
    Connected,
    Disconnected,
    Error
}

public sealed class SshSession : IDisposable
{
    private SshClient? _client;
    private ShellStream? _shellStream;
    private CancellationTokenSource? _cts;
    private Task? _readTask;
    private bool _disposed;

    public SessionState State { get; private set; } = SessionState.Idle;
    public string? LastError { get; private set; }
    public string ServerBanner { get; private set; } = string.Empty;

    public event Action<string>? DataReceived;
    public event Action<SessionState, string?>? StateChanged;

    public async Task ConnectAsync(
        ConnectionEntry entry,
        string password,
        uint initialCols = 100,
        uint initialRows = 30,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        Disconnect();
        SetState(SessionState.Connecting, $"Conectando a {entry.Username}@{entry.Host}:{entry.Port}...");

        var warning = ConnectionValidator.GetSshVersionWarning(entry.SshVersion);
        if (warning != null)
        {
            DataReceived?.Invoke($"\x1b[33m[Aviso SSH-1]\x1b[0m {warning}\r\n");
        }

        _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var token = _cts.Token;

        try
        {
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

                var connectionInfo = new ConnectionInfo(entry.Host, entry.Port, entry.Username, authMethods.ToArray())
                {
                    Timeout = TimeSpan.FromSeconds(15),
                    Encoding = Encoding.UTF8
                };

                var client = new SshClient(connectionInfo)
                {
                    KeepAliveInterval = TimeSpan.FromSeconds(30)
                };

                client.ErrorOccurred += (_, args) =>
                {
                    if (!token.IsCancellationRequested && _client == client)
                    {
                        LastError = args.Exception.Message;
                        SetState(SessionState.Error, args.Exception.Message);
                    }
                };

                token.ThrowIfCancellationRequested();
                client.Connect();

                if (!client.IsConnected)
                    throw new SshConnectionException("No se pudo establecer la conexión SSH.");

                ServerBanner = client.ConnectionInfo.ServerVersion ?? "SSH";

                var terminalModes = new Dictionary<TerminalModes, uint>
                {
                    { TerminalModes.ECHO, 53 }
                };

                var shell = client.CreateShellStream(
                    "xterm-256color",
                    Math.Max(initialCols, 20),
                    Math.Max(initialRows, 5),
                    0,
                    0,
                    131072,
                    terminalModes);

                _client = client;
                _shellStream = shell;
            }, token);

            SetState(SessionState.Connected, $"Conectado ({ServerBanner})");
            _readTask = Task.Run(() => ReadLoopAsync(_cts.Token), _cts.Token);
        }
        catch (OperationCanceledException)
        {
            Disconnect();
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            DataReceived?.Invoke($"\r\n\x1b[31m[Error de conexión]\x1b[0m {ex.Message}\r\n");
            CleanupClient();
            SetState(SessionState.Error, ex.Message);
        }
    }

    public void Send(string data)
    {
        var shell = _shellStream;
        if (shell == null || string.IsNullOrEmpty(data))
            return;

        try
        {
            var bytes = Encoding.UTF8.GetBytes(data);
            shell.Write(bytes, 0, bytes.Length);
            shell.Flush();
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            SetState(SessionState.Error, ex.Message);
        }
    }

    public void Resize(uint cols, uint rows)
    {
        var shell = _shellStream;
        if (shell == null)
            return;

        try
        {
            shell.ChangeWindowSize(Math.Max(cols, 20), Math.Max(rows, 5), 0, 0);
        }
        catch
        {
            // Ignore transient resize errors during connect/disconnect
        }
    }

    public void Disconnect()
    {
        var wasActive = State is SessionState.Connected or SessionState.Connecting;
        try { _cts?.Cancel(); } catch { }
        CleanupClient();
        if (wasActive)
        {
            DataReceived?.Invoke("\r\n\x1b[90m[Sesión SSH cerrada]\x1b[0m\r\n");
            SetState(SessionState.Disconnected, "Desconectado");
        }
    }

    private async Task ReadLoopAsync(CancellationToken token)
    {
        var buffer = new byte[32768];
        var decoder = Encoding.UTF8.GetDecoder();
        var charBuffer = new char[32768];

        try
        {
            var shell = _shellStream;
            if (shell == null) return;

            while (!token.IsCancellationRequested && _client is { IsConnected: true })
            {
                var read = await shell.ReadAsync(buffer.AsMemory(0, buffer.Length), token);
                if (read <= 0)
                {
                    if (_client is not { IsConnected: true })
                        break;
                    await Task.Delay(4, token);
                    continue;
                }

                var chars = decoder.GetChars(buffer, 0, read, charBuffer, 0, flush: false);
                if (chars > 0)
                {
                    DataReceived?.Invoke(new string(charBuffer, 0, chars));
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Normal disconnect
        }
        catch (Exception ex)
        {
            if (!token.IsCancellationRequested)
            {
                LastError = ex.Message;
                DataReceived?.Invoke($"\r\n\x1b[31m[Conexión interrumpida]\x1b[0m {ex.Message}\r\n");
                SetState(SessionState.Error, ex.Message);
                CleanupClient();
                return;
            }
        }

        if (!token.IsCancellationRequested && State == SessionState.Connected)
        {
            DataReceived?.Invoke("\r\n\x1b[90m[Conexión cerrada por el servidor]\x1b[0m\r\n");
            CleanupClient();
            SetState(SessionState.Disconnected, "Conexión cerrada por el servidor");
        }
    }

    private void CleanupClient()
    {
        var shell = Interlocked.Exchange(ref _shellStream, null);
        var client = Interlocked.Exchange(ref _client, null);

        try { shell?.Dispose(); } catch { }
        try
        {
            if (client is { IsConnected: true })
                client.Disconnect();
        }
        catch { }
        try { client?.Dispose(); } catch { }
    }

    private void SetState(SessionState state, string? message)
    {
        State = state;
        StateChanged?.Invoke(state, message);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Disconnect();
        _cts?.Dispose();
    }
}
