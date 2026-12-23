using System;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using SSHminator.Desktop.Views;

namespace SSHminator.Desktop;

public partial class App : Application
{
    private TrayIcon? _trayIcon;
    private MainWindow? _mainWindow;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _mainWindow = new MainWindow();
            desktop.MainWindow = _mainWindow;
            desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;

            SetupTrayIcon(desktop);
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void SetupTrayIcon(IClassicDesktopStyleApplicationLifetime desktop)
    {
        try
        {
            var menu = new NativeMenu();
            var toggleItem = new NativeMenuItem("Mostrar / Ocultar SSHminator");
            toggleItem.Click += (_, _) => _mainWindow?.ToggleGuakeVisibility();
            menu.Items.Add(toggleItem);
            menu.Items.Add(new NativeMenuItemSeparator());

            var exitItem = new NativeMenuItem("Salir");
            exitItem.Click += (_, _) => desktop.Shutdown();
            menu.Items.Add(exitItem);

            _trayIcon = new TrayIcon
            {
                ToolTipText = "SSHminator",
                Menu = menu,
                IsVisible = true
            };

            var icoPath = Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
            if (File.Exists(icoPath))
            {
                _trayIcon.Icon = new WindowIcon(icoPath);
                if (_mainWindow is not null)
                    _mainWindow.Icon = new WindowIcon(icoPath);
            }

            _trayIcon.Clicked += (_, _) => _mainWindow?.ToggleGuakeVisibility();
        }
        catch
        {
            // Tray icon may not be supported in minimal headless environments
        }
    }
}
