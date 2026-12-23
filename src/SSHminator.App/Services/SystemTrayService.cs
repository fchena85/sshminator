using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

namespace SSHminator.App.Services;

public sealed class SystemTrayService : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly ToolStripMenuItem _toggleItem;

    public event Action? ToggleRequested;
    public event Action? NewConnectionRequested;
    public event Action? SettingsRequested;
    public event Action? ExitRequested;

    public SystemTrayService()
    {
        var menu = new ContextMenuStrip();
        _toggleItem = new ToolStripMenuItem("Mostrar / Ocultar (F12)");
        _toggleItem.Click += (_, _) => ToggleRequested?.Invoke();

        var newItem = new ToolStripMenuItem("Nueva conexión...");
        newItem.Click += (_, _) => NewConnectionRequested?.Invoke();

        var settingsItem = new ToolStripMenuItem("Configuración...");
        settingsItem.Click += (_, _) => SettingsRequested?.Invoke();

        var exitItem = new ToolStripMenuItem("Salir de SSHminator");
        exitItem.Click += (_, _) => ExitRequested?.Invoke();

        menu.Items.Add(_toggleItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(newItem);
        menu.Items.Add(settingsItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exitItem);

        _notifyIcon = new NotifyIcon
        {
            Text = "SSHminator — SSH & RDP (Guake)",
            Icon = LoadEmbeddedIcon() ?? SystemIcons.Application,
            ContextMenuStrip = menu,
            Visible = true
        };

        _notifyIcon.DoubleClick += (_, _) => ToggleRequested?.Invoke();
    }

    public void UpdateHotkeyLabel(string hotkey)
    {
        _toggleItem.Text = $"Mostrar / Ocultar ({hotkey})";
        _notifyIcon.Text = $"SSHminator ({hotkey})";
    }

    public void ShowBalloon(string title, string message, ToolTipIcon icon = ToolTipIcon.Info)
    {
        try
        {
            _notifyIcon.ShowBalloonTip(3500, title, message, icon);
        }
        catch
        {
            // Ignore balloon errors on restricted shells
        }
    }

    private static Icon? LoadEmbeddedIcon()
    {
        try
        {
            var asm = Assembly.GetExecutingAssembly();
            using var stream = asm.GetManifestResourceStream("SSHminator.App.Assets.app.ico");
            if (stream != null)
                return new Icon(stream);
        }
        catch
        {
            // Ignore and fallback
        }
        return null;
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }
}
