using System.Threading;
using System.Windows;
using SSHminator.App.Services;
using SSHminator.App.Views;

namespace SSHminator.App;

public partial class App : System.Windows.Application
{
    private Mutex? _singleInstanceMutex;
    private EventWaitHandle? _showSignal;
    private CancellationTokenSource? _signalCts;
    private MainWindow? _mainWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += (_, args) =>
        {
            PortablePaths.LogError("Unhandled UI Exception", args.Exception);
            System.Windows.MessageBox.Show(
                $"Ocurrió un error inesperado:\n{args.Exception.Message}\n\nRevisá {PortablePaths.ErrorLogPath}",
                "SSHminator", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };

        const string mutexName = "Global\\SSHminator_SingleInstance_v1";
        const string signalName = "Global\\SSHminator_ShowSignal_v1";

        _singleInstanceMutex = new Mutex(true, mutexName, out bool isFirstInstance);
        if (!isFirstInstance)
        {
            // Ask existing running instance to drop down immediately
            try
            {
                using var existing = EventWaitHandle.OpenExisting(signalName);
                existing.Set();
            }
            catch { }
            Shutdown();
            return;
        }

        _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, signalName);
        _signalCts = new CancellationTokenSource();
        var token = _signalCts.Token;

        _ = Task.Run(() =>
        {
            while (!token.IsCancellationRequested)
            {
                if (_showSignal.WaitOne(500))
                {
                    Dispatcher.BeginInvoke(() => _mainWindow?.ShowFromExternalSignal());
                }
            }
        }, token);

        _mainWindow = new MainWindow();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _signalCts?.Cancel();
        _signalCts?.Dispose();
        _showSignal?.Dispose();
        try { _singleInstanceMutex?.ReleaseMutex(); } catch { }
        _singleInstanceMutex?.Dispose();
        base.OnExit(e);
    }
}
