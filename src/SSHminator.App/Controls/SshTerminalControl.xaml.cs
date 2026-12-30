using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using SSHminator.App.Services;
using SSHminator.Core.Models;
using SSHminator.Core.SSH;

namespace SSHminator.App.Controls;

public partial class SshTerminalControl : System.Windows.Controls.UserControl, IDisposable
{
    private const string VirtualHostName = "sshminator.local";
    private ConnectionEntry _entry;
    private string _password;
    private readonly AppSettings _settings;
    private readonly SshSession _session = new();
    private SftpBrowserControl? _sftpControl;
    private bool _syntaxHighlight;
    private bool _webViewReady;
    private bool _terminalReady;
    private bool _disposed;
    private bool _connectStarted;
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private readonly object _queueLock = new();
    private readonly System.Text.StringBuilder _pendingOutput = new();
    private bool _flushScheduled;

    public bool IsSftpOpen => _sftpControl != null;
    public event Action<SessionState, string?>? StateChanged;
    public event Action<bool>? SuppressBlurRequested;

    public SshTerminalControl(ConnectionEntry entry, string password, AppSettings settings, string? warningBanner = null)
    {
        InitializeComponent();
        _entry = entry;
        _password = password;
        _settings = settings;
        _syntaxHighlight = settings.EnableSshSyntaxHighlight;

        ProtocolBadge.Text = entry.SshVersion == SshProtocolVersion.Ssh1 ? "SSH-1" : "SSH-2";
        EndpointText.Text = $"{entry.Username}@{entry.Host}:{entry.Port}";
        StatusLabel.Text = "Inicializando terminal...";
        UpdateSyntaxHighlightButton();

        if (!string.IsNullOrEmpty(warningBanner))
        {
            QueueOrWriteOutput($"\x1b[33m[Aviso]\x1b[0m {warningBanner}\r\n");
        }

        _session.DataReceived += OnSshDataReceived;
        _session.StateChanged += OnSshStateChanged;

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
            PortablePaths.LogError("WebView2 Init", ex);
            TerminalWebView.Visibility = Visibility.Collapsed;
            FallbackPanel.Visibility = Visibility.Visible;
            FallbackMessage.Text =
                $"No se pudo iniciar la consola embebida (WebView2): {ex.Message}\n\n" +
                "En Windows 11 ya viene preinstalado. En Windows 10 instalá 'Microsoft Edge WebView2 Runtime (Evergreen)'.";
            OnSshStateChanged(SessionState.Error, "WebView2 no disponible");
        }
    }

    private async void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (_disposed) return;

        try
        {
            var raw = e.TryGetWebMessageAsString();
            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;
            if (!root.TryGetProperty("type", out var typeProp)) return;

            var type = typeProp.GetString();
            switch (type)
            {
                case "ready":
                    _terminalReady = true;
                    SendConfig();
                    FlushPendingOutput();

                    var initCols = root.TryGetProperty("cols", out var c) ? (uint)Math.Max(20, c.GetInt32()) : 100u;
                    var initRows = root.TryGetProperty("rows", out var r) ? (uint)Math.Max(5, r.GetInt32()) : 30u;

                    if (!_connectStarted)
                    {
                        _connectStarted = true;
                        await _session.ConnectAsync(_entry, _password, initCols, initRows);
                    }
                    break;

                case "data":
                    if (root.TryGetProperty("data", out var dataProp))
                        _session.Send(dataProp.GetString() ?? string.Empty);
                    break;

                case "resize":
                    if (root.TryGetProperty("cols", out var rc) && root.TryGetProperty("rows", out var rr))
                        _session.Resize((uint)Math.Max(20, rc.GetInt32()), (uint)Math.Max(5, rr.GetInt32()));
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
                            _session.Send(clip);
                    }
                    break;
            }
        }
        catch (Exception ex)
        {
            PortablePaths.LogError("SSH WebMessage", ex);
        }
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
        _settings.EnableSshSyntaxHighlight = settings.EnableSshSyntaxHighlight;
        _syntaxHighlight = settings.EnableSshSyntaxHighlight;
        UpdateSyntaxHighlightButton();
        if (_terminalReady)
            SendConfig();
    }

    private void UpdateSyntaxHighlightButton()
    {
        SyntaxHighlightBtn.Content = _syntaxHighlight ? "Colores: ON" : "Colores: OFF";
        SyntaxHighlightBtn.Foreground = _syntaxHighlight
            ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(52, 211, 153))
            : new SolidColorBrush(System.Windows.Media.Color.FromRgb(143, 161, 189));
    }

    private void ToggleSyntaxHighlight_Click(object sender, RoutedEventArgs e)
    {
        _syntaxHighlight = !_syntaxHighlight;
        UpdateSyntaxHighlightButton();
        FocusTerminal();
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

    private void OnSshDataReceived(string text)
    {
        var output = _syntaxHighlight ? AnsiSyntaxHighlighter.HighlightIfPlain(text) : text;
        QueueOrWriteOutput(output);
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
        catch
        {
            // Ignore errors while tearing down WebView2
        }
    }

    private void OnSshStateChanged(SessionState state, string? message)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (_disposed) return;

            StatusLabel.Text = message ?? state.ToString();
            StatusDot.Fill = new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(state switch
            {
                SessionState.Connected => "#10B981",
                SessionState.Connecting => "#F59E0B",
                SessionState.Error => "#F43F5E",
                _ => "#64748B"
            }));

            StateChanged?.Invoke(state, message);
        });
    }

    public async Task OpenSftpAsync()
    {
        if (_disposed) return;

        if (_sftpControl == null)
        {
            var sftp = new SftpBrowserControl(_entry, _password);
            sftp.CloseRequested += CloseSftp;
            sftp.SuppressBlurRequested += suppress => SuppressBlurRequested?.Invoke(suppress);
            _sftpControl = sftp;
            SftpHost.Children.Clear();
            SftpHost.Children.Add(sftp);
        }

        SftpSplitterCol.Width = new GridLength(4);
        SftpCol.MinWidth = 280;
        SftpCol.Width = new GridLength(1, GridUnitType.Star);
        SftpSplitter.Visibility = Visibility.Visible;
        SftpHost.Visibility = Visibility.Visible;
        SftpToggleBtn.Content = "📂 Cerrar SFTP";

        if (_terminalReady)
            PostToWeb(new { type = "fit" });

        await _sftpControl.ConnectAndLoadAsync();
    }

    public void CloseSftp()
    {
        if (_sftpControl != null)
        {
            _sftpControl.Dispose();
            _sftpControl = null;
        }

        SftpHost.Children.Clear();
        SftpHost.Visibility = Visibility.Collapsed;
        SftpSplitter.Visibility = Visibility.Collapsed;
        SftpCol.MinWidth = 0;
        SftpCol.Width = new GridLength(0);
        SftpSplitterCol.Width = new GridLength(0);
        SftpToggleBtn.Content = "📂 SFTP";

        if (_terminalReady)
            PostToWeb(new { type = "fit" });
    }

    private async void ToggleSftp_Click(object sender, RoutedEventArgs e)
    {
        if (IsSftpOpen)
            CloseSftp();
        else
            await OpenSftpAsync();
    }

    private void SftpSplitter_DragCompleted(object sender, System.Windows.Controls.Primitives.DragCompletedEventArgs e)
    {
        if (_terminalReady)
            PostToWeb(new { type = "fit" });
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        if (_terminalReady)
            PostToWeb(new { type = "clear" });
    }

    private async void Reconnect_Click(object sender, RoutedEventArgs e)
    {
        await ReconnectAsync(_entry, _password);
    }

    public async Task ReconnectAsync(ConnectionEntry entry, string password)
    {
        if (_disposed) return;
        _entry = entry;
        _password = password;
        ProtocolBadge.Text = entry.SshVersion == SshProtocolVersion.Ssh1 ? "SSH-1" : "SSH-2";
        EndpointText.Text = $"{entry.Username}@{entry.Host}:{entry.Port}";

        if (IsSftpOpen)
            CloseSftp();

        if (_terminalReady)
            PostToWeb(new { type = "clear" });

        await _session.ConnectAsync(_entry, _password);
        FocusTerminal();
    }

    private void Disconnect_Click(object sender, RoutedEventArgs e)
    {
        _session.Disconnect();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        CloseSftp();
        _session.DataReceived -= OnSshDataReceived;
        _session.StateChanged -= OnSshStateChanged;
        _session.Dispose();

        try { TerminalWebView.Dispose(); } catch { }
    }
}
