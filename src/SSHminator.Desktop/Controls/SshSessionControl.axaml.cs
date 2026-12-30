using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Threading;
using SSHminator.Core.Models;
using SSHminator.Core.SSH;

namespace SSHminator.Desktop.Controls;

public partial class SshSessionControl : UserControl, IDisposable
{
    private ConnectionEntry _entry;
    private string _password;
    private readonly SshSession _session = new();
    private SftpBrowserControl? _sftpControl;
    private uint _cols = 100;
    private uint _rows = 30;
    private bool _sftpOpen;

    public event Action<SessionState, string?>? StateChanged;

    public SshSessionControl(ConnectionEntry entry, string password, AppSettings settings)
    {
        InitializeComponent();
        _entry = entry;
        _password = password;

        TxtEndpoint.Text = $"{entry.Username}@{entry.Host}:{entry.Port}";
        ApplyTheme(settings);

        Terminal.InputSubmitted += data => _session.Send(data);
        Terminal.TerminalResized += (c, r) =>
        {
            _cols = c;
            _rows = r;
            _session.Resize(c, r);
        };

        _session.DataReceived += chunk =>
        {
            var colored = AnsiSyntaxHighlighter.HighlightIfPlain(chunk);
            Terminal.AppendText(colored);
        };

        _session.StateChanged += (state, msg) =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                TxtState.Text = state switch
                {
                    SessionState.Connecting => "Conectando...",
                    SessionState.Connected => "Conectado",
                    SessionState.Disconnected => "Desconectado",
                    SessionState.Error => $"Error: {msg}",
                    _ => state.ToString()
                };
                StateChanged?.Invoke(state, msg);
            });
        };

        BtnToggleSftp.Click += async (_, _) => await ToggleSftpAsync();
        BtnReconnect.Click += async (_, _) => await ConnectAsync();
    }

    public void ApplyTheme(AppSettings settings)
    {
        Terminal.ApplyTheme(settings.TerminalThemeId, settings.TerminalFontFamily, settings.TerminalFontSize);
    }

    public async Task ConnectAsync()
    {
        Terminal.Clear();
        Terminal.AppendText($"\x1b[36mConectando a {_entry.Username}@{_entry.Host}:{_entry.Port}...\x1b[0m\r\n");
        await _session.ConnectAsync(_entry, _password, _cols, _rows);
        Terminal.Focus();
    }

    public async Task ReconnectAsync(ConnectionEntry entry, string password)
    {
        _entry = entry;
        _password = password;
        TxtEndpoint.Text = $"{entry.Username}@{entry.Host}:{entry.Port}";

        if (_sftpOpen)
            CloseSftp();

        await ConnectAsync();
    }

    public async Task ToggleSftpAsync()
    {
        if (_sftpOpen)
        {
            CloseSftp();
            return;
        }

        _sftpControl = new SftpBrowserControl();
        _sftpControl.CloseRequested += CloseSftp;
        SftpHost.Content = _sftpControl;

        SplitGrid.ColumnDefinitions = new ColumnDefinitions("*,4,420");
        Splitter.IsVisible = true;
        SftpHost.IsVisible = true;
        _sftpOpen = true;
        BtnToggleSftp.Content = "✕ Cerrar SFTP";

        await _sftpControl.ConnectAndBrowseAsync(_entry, _password);
    }

    public void CloseSftp()
    {
        if (!_sftpOpen) return;
        _sftpOpen = false;
        Splitter.IsVisible = false;
        SftpHost.IsVisible = false;
        SftpHost.Content = null;
        SplitGrid.ColumnDefinitions = new ColumnDefinitions("*,0,0");
        _sftpControl?.Dispose();
        _sftpControl = null;
        BtnToggleSftp.Content = "📂 SFTP";
    }

    public void Disconnect()
    {
        _session.Disconnect();
    }

    public void Dispose()
    {
        CloseSftp();
        _session.Dispose();
    }
}
