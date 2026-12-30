using System.IO;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using SSHminator.App.Interop;
using SSHminator.App.Services;
using SSHminator.Core.Models;
using SSHminator.Core.SSH;

namespace SSHminator.App.Controls;

public partial class CmdTerminalControl : System.Windows.Controls.UserControl, IDisposable
{
    private const string VirtualHostName = "sshminator.local";
    private readonly ConnectionEntry _entry;
    private readonly AppSettings _settings;
    private ConPtySession? _pty;
    private bool _webViewReady;
    private bool _terminalReady;
    private bool _disposed;
    private bool _started;
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private readonly object _queueLock = new();
    private readonly StringBuilder _pendingOutput = new();
    private bool _flushScheduled;

    public event Action<SessionState, string?>? StateChanged;

    public CmdTerminalControl(ConnectionEntry entry, AppSettings settings)
    {
        InitializeComponent();
        _entry = entry;
        _settings = settings;

        EndpointText.Text = string.IsNullOrWhiteSpace(entry.CmdWorkingDirectory)
            ? "cmd.exe (Local)"
            : $"cmd.exe · {entry.CmdWorkingDirectory}";
        StatusLabel.Text = "Inicializando consola...";

        if (!string.IsNullOrWhiteSpace(_entry.CmdStartupCommands))
            RunBatchBtn.Visibility = Visibility.Visible;

        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_webViewReady || _disposed) return;

        try
        {
            var assetsDir = SharedWebViewEnvironment.EnsureAssetsExtracted();
            var env = await SharedWebViewEnvironment.GetAsync();

            await TerminalWebView.EnsureCoreWebView2Async(env);

            var core = TerminalWebView.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = false;

            core.SetVirtualHostNameToFolderMapping(
                VirtualHostName,
                assetsDir,
                CoreWebView2HostResourceAccessKind.Allow);

            core.WebMessageReceived += OnWebMessageReceived;
            TerminalWebView.Source = new Uri($"https://{VirtualHostName}/terminal.html");
            _webViewReady = true;
        }
        catch (Exception ex)
        {
            PortablePaths.LogError("CMD WebView2 Init", ex);
            TerminalWebView.Visibility = Visibility.Collapsed;
            FallbackPanel.Visibility = Visibility.Visible;
            FallbackMessage.Text = $"No se pudo iniciar la consola embebida (WebView2): {ex.Message}";
            SetState(SessionState.Error, "WebView2 no disponible");
        }
    }

    private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (_disposed) return;

        try
        {
            var raw = e.TryGetWebMessageAsString();
            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;
            if (!root.TryGetProperty("type", out var typeProp)) return;

            switch (typeProp.GetString())
            {
                case "ready":
                    _terminalReady = true;
                    SendConfig();
                    FlushPendingOutput();

                    var cols = root.TryGetProperty("cols", out var c) ? (short)Math.Max(20, c.GetInt32()) : (short)100;
                    var rows = root.TryGetProperty("rows", out var r) ? (short)Math.Max(5, r.GetInt32()) : (short)30;

                    if (!_started)
                    {
                        _started = true;
                        StartCmdProcess(cols, rows);
                    }
                    break;

                case "data":
                    if (root.TryGetProperty("data", out var dataProp))
                        _pty?.Send(dataProp.GetString() ?? string.Empty);
                    break;

                case "resize":
                    if (root.TryGetProperty("cols", out var rc) && root.TryGetProperty("rows", out var rr))
                        _pty?.Resize((short)Math.Max(20, rc.GetInt32()), (short)Math.Max(5, rr.GetInt32()));
                    break;

                case "copy":
                    if (root.TryGetProperty("text", out var txt))
                    {
                        var text = txt.GetString();
                        if (!string.IsNullOrEmpty(text))
                            System.Windows.Clipboard.SetText(text);
                    }
                    break;

                case "pasteRequest":
                    if (System.Windows.Clipboard.ContainsText())
                    {
                        var clip = System.Windows.Clipboard.GetText();
                        if (!string.IsNullOrEmpty(clip))
                            _pty?.Send(clip);
                    }
                    break;
            }
        }
        catch (Exception ex)
        {
            PortablePaths.LogError("CMD WebMessage", ex);
        }
    }

    private void StartCmdProcess(short cols, short rows)
    {
        StopCmdProcess();
        SetState(SessionState.Connecting, "Iniciando cmd.exe...");

        try
        {
            var pty = new ConPtySession();
            int startupSent = string.IsNullOrWhiteSpace(_entry.CmdStartupCommands) ? 1 : 0;

            pty.DataReceived += text =>
            {
                QueueOrWriteOutput(text);
                if (startupSent == 0 && Interlocked.Exchange(ref startupSent, 1) == 0)
                {
                    _ = Task.Run(async () =>
                    {
                        await Task.Delay(120);
                        if (!_disposed && _pty == pty)
                            SendStartupCommands(pty);
                    });
                }
            };

            pty.Exited += code => Dispatcher.BeginInvoke(() =>
            {
                if (_disposed) return;
                QueueOrWriteOutput($"\r\n\x1b[90m[cmd.exe finalizó con código {code}]\x1b[0m\r\n");
                SetState(SessionState.Disconnected, $"Finalizado (código {code})");
            });

            pty.Start("cmd.exe", _entry.CmdWorkingDirectory, cols, rows);
            _pty = pty;
            SetState(SessionState.Connected, string.IsNullOrWhiteSpace(_entry.CmdStartupCommands)
                ? "CMD activa"
                : "CMD activa (comandos ejecutados)");
        }
        catch (Exception ex)
        {
            PortablePaths.LogError("CMD ConPTY Start", ex);
            QueueOrWriteOutput($"\r\n\x1b[31m[Error iniciando CMD]\x1b[0m {ex.Message}\r\n");
            SetState(SessionState.Error, ex.Message);
        }
    }

    private void SendStartupCommands(ConPtySession pty)
    {
        if (string.IsNullOrWhiteSpace(_entry.CmdStartupCommands)) return;
        var lines = _entry.CmdStartupCommands
            .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var line in lines)
        {
            pty.Send(line + "\r\n");
        }
    }

    private void StopCmdProcess()
    {
        var old = Interlocked.Exchange(ref _pty, null);
        try { old?.Dispose(); } catch { }
    }

    public void Reconnect()
    {
        if (_disposed) return;
        if (_terminalReady)
            PostToWeb(new { type = "clear" });
        StartCmdProcess(100, 30);
        FocusTerminal();
    }

    public void FocusTerminal()
    {
        if (!_terminalReady || _disposed) return;
        TerminalWebView.Focus();
        PostToWeb(new { type = "fit" });
        PostToWeb(new { type = "focus" });
    }

    public void ApplySettings(AppSettings settings)
    {
        _settings.TerminalThemeId = settings.TerminalThemeId;
        _settings.TerminalFontSize = settings.TerminalFontSize;
        _settings.TerminalFontFamily = settings.TerminalFontFamily;
        _settings.TerminalScrollback = settings.TerminalScrollback;
        if (_terminalReady)
            SendConfig();
    }

    private void SendConfig()
    {
        var theme = TerminalThemes.Resolve(_settings.TerminalThemeId);
        PostToWeb(new
        {
            type = "config",
            fontSize = _settings.TerminalFontSize,
            fontFamily = _settings.TerminalFontFamily,
            scrollback = _settings.TerminalScrollback,
            theme
        });
    }

    private void QueueOrWriteOutput(string text)
    {
        if (_disposed || string.IsNullOrEmpty(text)) return;

        bool scheduleFlush = false;
        lock (_queueLock)
        {
            _pendingOutput.Append(text);
            if (_terminalReady && !_flushScheduled)
            {
                _flushScheduled = true;
                scheduleFlush = true;
            }
        }

        if (scheduleFlush)
        {
            Dispatcher.BeginInvoke(FlushPendingOutput);
        }
    }

    private void FlushPendingOutput()
    {
        string batch;
        lock (_queueLock)
        {
            _flushScheduled = false;
            if (_pendingOutput.Length == 0) return;
            batch = _pendingOutput.ToString();
            _pendingOutput.Clear();
        }

        if (!_disposed && _terminalReady)
            PostToWeb(new { type = "write", data = batch });
    }

    private void PostToWeb(object payload)
    {
        try
        {
            if (!_disposed && TerminalWebView.CoreWebView2 != null)
            {
                var json = JsonSerializer.Serialize(payload, JsonOpts);
                TerminalWebView.CoreWebView2.PostWebMessageAsString(json);
            }
        }
        catch { }
    }

    private void SetState(SessionState state, string message)
    {
        StatusLabel.Text = message;
        StatusDot.Fill = new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(state switch
        {
            SessionState.Connected => "#10B981",
            SessionState.Connecting => "#F59E0B",
            SessionState.Error => "#F43F5E",
            _ => "#64748B"
        }));

        StateChanged?.Invoke(state, message);
    }

    private void RunBatch_Click(object sender, RoutedEventArgs e)
    {
        if (_pty == null || string.IsNullOrWhiteSpace(_entry.CmdStartupCommands)) return;
        var lines = _entry.CmdStartupCommands
            .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var line in lines)
        {
            _pty.Send(line + "\r\n");
        }
        FocusTerminal();
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        if (_terminalReady) PostToWeb(new { type = "clear" });
        FocusTerminal();
    }

    private void Restart_Click(object sender, RoutedEventArgs e)
    {
        if (_disposed) return;
        if (_terminalReady) PostToWeb(new { type = "clear" });
        StartCmdProcess(100, 30);
        FocusTerminal();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        StopCmdProcess();
        try { TerminalWebView.Dispose(); } catch { }
    }
}
