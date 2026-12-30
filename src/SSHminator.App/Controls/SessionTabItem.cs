using System.ComponentModel;
using System.Runtime.CompilerServices;
using SSHminator.Core.Models;
using SSHminator.Core.SSH;

namespace SSHminator.App.Controls;

public sealed class SessionTabItem : INotifyPropertyChanged, IDisposable
{
    private string _title;
    private SessionState _state = SessionState.Idle;
    private string _statusText = "Iniciando...";
    private bool _isActive;
    private bool _isHiddenInBackground;

    public string TabId { get; } = Guid.NewGuid().ToString("N");
    public ConnectionEntry Connection { get; set; }
    public ConnectionProtocol Protocol => Connection.Protocol;
    public System.Windows.Controls.UserControl View { get; }
    private readonly Action _disposeAction;

    public string Title
    {
        get => _title;
        set { if (_title != value) { _title = value; OnPropertyChanged(); } }
    }

    public SessionState State
    {
        get => _state;
        set
        {
            if (_state != value)
            {
                _state = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(StatusDotColor));
                OnPropertyChanged(nameof(IsConnectedOrConnecting));
            }
        }
    }

    public string StatusText
    {
        get => _statusText;
        set { if (_statusText != value) { _statusText = value; OnPropertyChanged(); } }
    }

    public bool IsActive
    {
        get => _isActive;
        set { if (_isActive != value) { _isActive = value; OnPropertyChanged(); } }
    }

    public bool IsHiddenInBackground
    {
        get => _isHiddenInBackground;
        set { if (_isHiddenInBackground != value) { _isHiddenInBackground = value; OnPropertyChanged(); } }
    }

    public bool IsConnectedOrConnecting => State is SessionState.Connected or SessionState.Connecting;

    public string StatusDotColor => State switch
    {
        SessionState.Connected => "#10B981",
        SessionState.Connecting => "#F59E0B",
        SessionState.Error => "#F43F5E",
        _ => "#64748B"
    };

    public string Subtitle => $"{Connection.Username}@{Connection.Host}:{Connection.Port}";

    public SessionTabItem(ConnectionEntry connection, System.Windows.Controls.UserControl view, Action disposeAction)
    {
        Connection = connection;
        _title = connection.Name;
        View = view;
        _disposeAction = disposeAction;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public void Dispose() => _disposeAction();
}
