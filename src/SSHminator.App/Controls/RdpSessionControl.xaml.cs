using System.Windows;
using System.Windows.Forms;
using System.Windows.Media;
using System.Windows.Threading;
using SSHminator.App.Services;
using SSHminator.Core.Models;
using SSHminator.Core.SSH;

namespace SSHminator.App.Controls;

/// <summary>
/// Hosts Microsoft Terminal Services ActiveX control via AxHost without compile-time aximp.exe dependency.
/// Uses verified Windows CLSIDs from Microsoft Learn with automatic fallback across versions.
/// </summary>
internal sealed class EmbeddedRdpAxHost : AxHost
{
    public EmbeddedRdpAxHost(string clsid) : base(clsid)
    {
    }

    public object? GetOcxObject() => GetOcx();
}

public partial class RdpSessionControl : System.Windows.Controls.UserControl, IDisposable
{
    private static readonly string[] RdpClsids =
    {
        "A0C63C30-F08D-4AB4-907C-34905D770C7D", // MsRdpClient10NotSafeForScripting (Win10/11)
        "8B918B82-7985-4C24-89DF-C33AD2BBFBCD", // MsRdpClient9NotSafeForScripting
        "A3BC03A0-041D-42E3-AD22-882B7865C9C5", // MsRdpClient8NotSafeForScripting
        "54D38BF7-B1EF-4479-9674-1BD6EA465258"  // MsRdpClient7NotSafeForScripting
    };

    private ConnectionEntry _entry;
    private string _password;
    private readonly DispatcherTimer _statusTimer;
    private EmbeddedRdpAxHost? _axHost;
    private dynamic? _ocx;
    private bool _smartSizing;
    private bool _initialized;
    private bool _disposed;
    private int _lastConnectedCode = -1;

    public event Action<SessionState, string?>? StateChanged;

    public RdpSessionControl(ConnectionEntry entry, string password, string? warningBanner = null)
    {
        InitializeComponent();
        _entry = entry;
        _password = password;
        _smartSizing = entry.RdpSmartSizing;

        EndpointText.Text = string.IsNullOrWhiteSpace(entry.Domain)
            ? $"{entry.Username}@{entry.Host}:{entry.Port}"
            : $"{entry.Domain}\\{entry.Username}@{entry.Host}:{entry.Port}";

        StatusLabel.Text = warningBanner ?? "Preparando Escritorio Remoto...";
        UpdateSmartSizingButton();

        _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _statusTimer.Tick += PollConnectionStatus;

        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_initialized || _disposed) return;
        _initialized = true;
        InitializeAndConnect();
    }

    private void InitializeAndConnect()
    {
        OverlayPanel.Visibility = Visibility.Collapsed;
        SetSessionState(SessionState.Connecting, $"Conectando a {_entry.Host}:{_entry.Port}...");

        Exception? lastError = null;
        EmbeddedRdpAxHost? created = null;

        foreach (var clsid in RdpClsids)
        {
            try
            {
                var host = new EmbeddedRdpAxHost(clsid)
                {
                    Dock = DockStyle.Fill
                };
                RdpHostContainer.Child = host;
                host.CreateControl();
                var ocx = host.GetOcxObject();
                if (ocx != null)
                {
                    created = host;
                    _ocx = ocx;
                    break;
                }
            }
            catch (Exception ex)
            {
                lastError = ex;
                RdpHostContainer.Child = null;
            }
        }

        if (created == null || _ocx == null)
        {
            ShowOverlay(
                "No se pudo cargar el control RDP embebido",
                $"Detalle: {lastError?.Message ?? "ActiveX MSTSC no disponible"}\nPodés abrir esta sesión directamente con 'Abrir en mstsc.exe'.");
            SetSessionState(SessionState.Error, "ActiveX RDP no disponible");
            return;
        }

        _axHost = created;
        StartRdpConnect();
    }

    private void StartRdpConnect()
    {
        if (_ocx == null || _disposed) return;

        try
        {
            dynamic ocx = _ocx;
            ocx.Server = _entry.Host;
            ocx.UserName = _entry.Username;

            if (!string.IsNullOrWhiteSpace(_entry.Domain))
                ocx.Domain = _entry.Domain;

            ocx.ColorDepth = 32;

            var width = (int)Math.Max(800, RdpHostContainer.ActualWidth > 200 ? RdpHostContainer.ActualWidth : 1280);
            var height = (int)Math.Max(600, RdpHostContainer.ActualHeight > 200 ? RdpHostContainer.ActualHeight : 720);
            ocx.DesktopWidth = width;
            ocx.DesktopHeight = height;

            dynamic adv = ocx.AdvancedSettings9 ?? ocx.AdvancedSettings8 ?? ocx.AdvancedSettings7 ?? ocx.AdvancedSettings2;
            adv.RDPPort = _entry.Port;
            adv.EnableCredSspSupport = true;
            adv.NegotiateSecurityLayer = true;
            adv.SmartSizing = _smartSizing;
            adv.RedirectClipboard = _entry.RdpRedirectClipboard;
            adv.AuthenticationLevel = _entry.RdpIgnoreCertWarnings ? 0u : 2u;
            adv.DisplayConnectionBar = true;
            try { adv.ConnectionBarShowPinButton = true; } catch { }
            try { adv.BitmapPeristence = 1; } catch { }
            try { adv.Compress = 1; } catch { }

            if (!string.IsNullOrEmpty(_password))
            {
                adv.ClearTextPassword = _password;
            }

            _lastConnectedCode = -1;
            OverlayPanel.Visibility = Visibility.Collapsed;
            SetSessionState(SessionState.Connecting, $"Conectando a {_entry.Host}:{_entry.Port}...");
            ocx.Connect();
            _statusTimer.Start();
        }
        catch (Exception ex)
        {
            PortablePaths.LogError("RDP Connect", ex);
            ShowOverlay("Error al iniciar la conexión RDP", ex.Message);
            SetSessionState(SessionState.Error, ex.Message);
        }
    }

    private void PollConnectionStatus(object? sender, EventArgs e)
    {
        if (_ocx == null || _disposed) return;

        try
        {
            // IMsTscAx.Connected: 0 = disconnected, 1 = connected, 2 = establishing
            int state = Convert.ToInt32(_ocx.Connected);
            if (state == _lastConnectedCode) return;

            var prev = _lastConnectedCode;
            _lastConnectedCode = state;

            switch (state)
            {
                case 1:
                    OverlayPanel.Visibility = Visibility.Collapsed;
                    SetSessionState(SessionState.Connected, $"Conectado ({_entry.Host}:{_entry.Port})");
                    break;
                case 2:
                    SetSessionState(SessionState.Connecting, $"Negociando sesión con {_entry.Host}...");
                    break;
                case 0 when prev is 1 or 2:
                    _statusTimer.Stop();
                    string reasonText = "La sesión de Escritorio Remoto finalizó.";
                    try
                    {
                        var extReason = Convert.ToInt32(_ocx.ExtendedDisconnectReason);
                        if (extReason != 0)
                            reasonText = $"Desconectado (código {extReason}). Verificá credenciales, red o puerto {_entry.Port}.";
                    }
                    catch { }

                    ShowOverlay("Sesión RDP desconectada", reasonText);
                    SetSessionState(SessionState.Disconnected, "Desconectado");
                    break;
            }
        }
        catch (Exception ex)
        {
            _statusTimer.Stop();
            PortablePaths.LogError("RDP Poll", ex);
        }
    }

    private void ShowOverlay(string title, string detail)
    {
        OverlayTitle.Text = title;
        OverlayDetail.Text = detail;
        OverlayPanel.Visibility = Visibility.Visible;
    }

    private void SetSessionState(SessionState state, string message)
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

    private void UpdateSmartSizingButton()
    {
        SmartSizingBtn.Content = _smartSizing ? "Ajustar: ON" : "Ajustar: OFF";
        SmartSizingBtn.Foreground = _smartSizing
            ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(56, 189, 248))
            : new SolidColorBrush(System.Windows.Media.Color.FromRgb(143, 161, 189));
    }

    private void ToggleSmartSizing_Click(object sender, RoutedEventArgs e)
    {
        _smartSizing = !_smartSizing;
        UpdateSmartSizingButton();
        try
        {
            if (_ocx != null)
            {
                dynamic adv = _ocx.AdvancedSettings9 ?? _ocx.AdvancedSettings7 ?? _ocx.AdvancedSettings2;
                adv.SmartSizing = _smartSizing;
            }
        }
        catch { }
    }

    private void FullScreen_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_ocx != null && Convert.ToInt32(_ocx.Connected) == 1)
                _ocx.FullScreen = true;
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"No se pudo activar pantalla completa: {ex.Message}", "RDP",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OpenExternal_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            ExternalRdpLauncher.Launch(_entry, _password);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"No se pudo iniciar mstsc.exe: {ex.Message}", "RDP",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Reconnect_Click(object sender, RoutedEventArgs e)
    {
        Reconnect(_entry, _password);
    }

    public void Reconnect(ConnectionEntry entry, string password)
    {
        if (_disposed) return;
        _entry = entry;
        _password = password;
        EndpointText.Text = string.IsNullOrWhiteSpace(entry.Domain)
            ? $"{entry.Username}@{entry.Host}:{entry.Port}"
            : $"{entry.Domain}\\{entry.Username}@{entry.Host}:{entry.Port}";

        DisconnectCore();
        if (_ocx == null)
            InitializeAndConnect();
        else
            StartRdpConnect();
    }

    private void Disconnect_Click(object sender, RoutedEventArgs e)
    {
        DisconnectCore();
        ShowOverlay("Sesión RDP cerrada", "Podés volver a conectarte cuando lo necesites.");
        SetSessionState(SessionState.Disconnected, "Desconectado");
    }

    private void DisconnectCore()
    {
        _statusTimer.Stop();
        try
        {
            if (_ocx != null && Convert.ToInt32(_ocx.Connected) != 0)
                _ocx.Disconnect();
        }
        catch { }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        DisconnectCore();
        _ocx = null;
        try { RdpHostContainer.Child = null; } catch { }
        try { _axHost?.Dispose(); } catch { }
        try { RdpHostContainer.Dispose(); } catch { }
    }
}
