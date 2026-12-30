using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia.Controls;
using SSHminator.Core.Models;

namespace SSHminator.Desktop.Controls;

public sealed class SessionTabItem : INotifyPropertyChanged, IDisposable
{
    private string _title;
    private string _statusText = "Conectando...";
    private bool _isHiddenInBackground;

    public SessionTabItem(
        ConnectionEntry entry,
        Control contentControl,
        Action? disconnectAction = null)
    {
        Id = Guid.NewGuid().ToString("N");
        Entry = entry;
        _title = entry.Name;
        ContentControl = contentControl;
        DisconnectAction = disconnectAction;
    }

    public string Id { get; }
    public ConnectionEntry Entry { get; set; }
    public Control ContentControl { get; }
    public Action? DisconnectAction { get; }

    public string ProtocolBadge => Entry.Protocol switch
    {
        ConnectionProtocol.Ssh => "SSH",
        ConnectionProtocol.Rdp => "RDP",
        ConnectionProtocol.Cmd => "SHELL",
        _ => "TERM"
    };

    public string Title
    {
        get => _title;
        set
        {
            if (_title == value) return;
            _title = value;
            OnPropertyChanged();
        }
    }

    public string StatusText
    {
        get => _statusText;
        set
        {
            if (_statusText == value) return;
            _statusText = value;
            OnPropertyChanged();
        }
    }

    public bool IsHiddenInBackground
    {
        get => _isHiddenInBackground;
        set
        {
            if (_isHiddenInBackground == value) return;
            _isHiddenInBackground = value;
            OnPropertyChanged();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public void Dispose()
    {
        DisconnectAction?.Invoke();
        if (ContentControl is IDisposable disposable)
            disposable.Dispose();
    }
}
