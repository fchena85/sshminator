using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SSHminator.App.Views;
using SSHminator.Core.Models;
using SSHminator.Core.Security;
using SSHminator.Core.SSH;

namespace SSHminator.App.Controls;

public partial class SftpBrowserControl : System.Windows.Controls.UserControl, IDisposable
{
    private readonly ConnectionEntry _entry;
    private readonly string _password;
    private readonly SftpSessionService _sftp = new();
    private bool _disposed;

    public event Action? CloseRequested;
    public event Action<bool>? SuppressBlurRequested;

    public SftpBrowserControl(ConnectionEntry entry, string password)
    {
        InitializeComponent();
        _entry = entry;
        _password = password;
    }

    public async Task ConnectAndLoadAsync()
    {
        if (_disposed) return;

        ErrorOverlay.Visibility = Visibility.Collapsed;
        SetStatus("#F59E0B", $"Conectando SFTP a {_entry.Host}...");

        try
        {
            await _sftp.ConnectAsync(_entry, _password);
            SetStatus("#10B981", $"SFTP conectado ({_entry.Host})");
            await LoadDirectoryAsync(_sftp.CurrentDirectory);
        }
        catch (Exception ex)
        {
            SetStatus("#F43F5E", "SFTP no disponible");
            ErrorDetailText.Text =
                $"El servidor no aceptó la conexión SFTP o no tiene el subsistema SFTP habilitado.\n\nDetalle: {ex.Message}";
            ErrorOverlay.Visibility = Visibility.Visible;
        }
    }

    private async Task LoadDirectoryAsync(string path)
    {
        if (_disposed || !_sftp.IsConnected) return;

        try
        {
            FooterText.Text = "Cargando...";
            var items = await _sftp.ListDirectoryAsync(path);
            PathBox.Text = _sftp.CurrentDirectory;
            FilesListView.ItemsSource = items;
            FooterText.Text = $"{items.Count} elemento(s) en {_sftp.CurrentDirectory}";
        }
        catch (Exception ex)
        {
            FooterText.Text = $"Error: {ex.Message}";
            ShowMessage($"No se pudo listar \"{path}\":\n{ex.Message}", "SFTP", MessageBoxImage.Error);
        }
    }

    private void SetStatus(string hexColor, string text)
    {
        StatusDot.Fill = new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hexColor));
        StatusText.Text = text;
    }

    private SftpItemInfo? SelectedItem => FilesListView.SelectedItem as SftpItemInfo;

    private async void FilesListView_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        var item = SelectedItem;
        if (item == null) return;

        if (item.IsDirectory)
            await LoadDirectoryAsync(item.FullPath);
        else if (CertificateInspector.IsCertificateFileName(item.Name))
            await OpenCertificateViewerAsync(item);
        else
            await OpenRemoteEditorAsync(item);
    }

    private void FilesListView_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        var item = SelectedItem;
        bool hasItem = item != null;
        bool isDir = item?.IsDirectory == true;
        bool isCert = item != null && !item.IsDirectory && CertificateInspector.IsCertificateFileName(item.Name);

        CtxOpenDir.Visibility = hasItem && isDir ? Visibility.Visible : Visibility.Collapsed;
        CtxViewCert.Visibility = isCert ? Visibility.Visible : Visibility.Collapsed;
        CtxEditFile.Visibility = hasItem && !isDir ? Visibility.Visible : Visibility.Collapsed;
        CtxDownload.Visibility = hasItem && !isDir ? Visibility.Visible : Visibility.Collapsed;
        CtxRename.IsEnabled = hasItem;
        CtxDelete.IsEnabled = hasItem;
    }

    private async void PathBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            var target = PathBox.Text.Trim();
            if (!string.IsNullOrEmpty(target))
                await LoadDirectoryAsync(target);
        }
    }

    private async void UpDir_Click(object sender, RoutedEventArgs e)
    {
        if (!_sftp.IsConnected) return;
        var parent = SftpSessionService.GetParentUnixPath(_sftp.CurrentDirectory);
        await LoadDirectoryAsync(parent);
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e)
    {
        if (_sftp.IsConnected)
            await LoadDirectoryAsync(_sftp.CurrentDirectory);
        else
            await ConnectAndLoadAsync();
    }

    private async void RetryConnect_Click(object sender, RoutedEventArgs e) => await ConnectAndLoadAsync();

    private void CloseSftp_Click(object sender, RoutedEventArgs e)
    {
        _sftp.Disconnect();
        CloseRequested?.Invoke();
    }

    private async void Upload_Click(object sender, RoutedEventArgs e)
    {
        if (!_sftp.IsConnected) return;

        SuppressBlurRequested?.Invoke(true);
        try
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = $"Subir archivo(s) a {_sftp.CurrentDirectory}",
                Multiselect = true
            };
            if (dlg.ShowDialog(Window.GetWindow(this)) != true) return;

            int uploaded = 0;
            int totalFiles = dlg.FileNames.Length;
            foreach (var localFile in dlg.FileNames)
            {
                var name = Path.GetFileName(localFile);
                var remotePath = SftpSessionService.CombineUnixPath(_sftp.CurrentDirectory, name);
                UpdateTransferProgress($"Subiendo {name} ({uploaded + 1}/{totalFiles})", 0, active: true);
                await _sftp.UploadFileAsync(localFile, remotePath, (pct, bytes, total) =>
                {
                    Dispatcher.BeginInvoke(() =>
                        UpdateTransferProgress($"Subiendo {name} ({SftpItemInfo.FormatSize((long)bytes)} / {SftpItemInfo.FormatSize(total)})", pct, active: true));
                });
                uploaded++;
            }

            UpdateTransferProgress(string.Empty, 100, active: false);
            await LoadDirectoryAsync(_sftp.CurrentDirectory);
            FooterText.Text = $"Se subieron {uploaded} archivo(s) a {_sftp.CurrentDirectory}";
        }
        catch (Exception ex)
        {
            UpdateTransferProgress(string.Empty, 0, active: false);
            ShowMessage($"Error al subir archivo(s):\n{ex.Message}", "Subir por SFTP", MessageBoxImage.Error);
        }
        finally
        {
            SuppressBlurRequested?.Invoke(false);
        }
    }

    private void UpdateTransferProgress(string label, int percent, bool active)
    {
        if (!active)
        {
            TransferPanel.Visibility = Visibility.Collapsed;
            return;
        }
        TransferPanel.Visibility = Visibility.Visible;
        TransferProgressBar.Value = percent;
        TransferPercentText.Text = $"{percent}%";
        FooterText.Text = $"{label} — {percent}%";
    }

    private async void NewFolder_Click(object sender, RoutedEventArgs e)
    {
        if (!_sftp.IsConnected) return;

        SuppressBlurRequested?.Invoke(true);
        try
        {
            var dlg = new InputPromptDialog("Nueva carpeta remota", $"Nombre de la carpeta en {_sftp.CurrentDirectory}:")
            {
                Owner = Window.GetWindow(this)
            };
            if (dlg.ShowDialog() != true) return;

            var target = SftpSessionService.CombineUnixPath(_sftp.CurrentDirectory, dlg.InputText);
            await _sftp.CreateDirectoryAsync(target);
            await LoadDirectoryAsync(_sftp.CurrentDirectory);
        }
        catch (Exception ex)
        {
            ShowMessage($"No se pudo crear la carpeta:\n{ex.Message}", "Nueva carpeta SFTP", MessageBoxImage.Error);
        }
        finally
        {
            SuppressBlurRequested?.Invoke(false);
        }
    }

    private async void CtxOpenDir_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedItem is { IsDirectory: true } item)
            await LoadDirectoryAsync(item.FullPath);
    }

    private async void CtxViewCert_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedItem is { IsDirectory: false } item)
            await OpenCertificateViewerAsync(item);
    }

    private async void CtxEditFile_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedItem is { IsDirectory: false } item)
            await OpenRemoteEditorAsync(item);
    }

    private async void CtxDownload_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedItem is not { IsDirectory: false } item) return;

        SuppressBlurRequested?.Invoke(true);
        try
        {
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Descargar archivo remoto",
                FileName = item.Name
            };
            if (dlg.ShowDialog(Window.GetWindow(this)) != true) return;

            UpdateTransferProgress($"Descargando {item.Name}", 0, active: true);
            await _sftp.DownloadFileAsync(item.FullPath, dlg.FileName, item.Size, (pct, bytes, total) =>
            {
                Dispatcher.BeginInvoke(() =>
                    UpdateTransferProgress($"Descargando {item.Name} ({SftpItemInfo.FormatSize((long)bytes)} / {SftpItemInfo.FormatSize(total)})", pct, active: true));
            });
            UpdateTransferProgress(string.Empty, 100, active: false);
            FooterText.Text = $"Descargado: {item.Name} (100%)";
        }
        catch (Exception ex)
        {
            UpdateTransferProgress(string.Empty, 0, active: false);
            ShowMessage($"Error al descargar \"{item.Name}\":\n{ex.Message}", "Descargar por SFTP", MessageBoxImage.Error);
        }
        finally
        {
            SuppressBlurRequested?.Invoke(false);
        }
    }

    private async void CtxRename_Click(object sender, RoutedEventArgs e)
    {
        var item = SelectedItem;
        if (item == null || !_sftp.IsConnected) return;

        SuppressBlurRequested?.Invoke(true);
        try
        {
            var dlg = new InputPromptDialog("Renombrar", $"Nuevo nombre para \"{item.Name}\":", item.Name)
            {
                Owner = Window.GetWindow(this)
            };
            if (dlg.ShowDialog() != true || dlg.InputText == item.Name) return;

            var parent = SftpSessionService.GetParentUnixPath(item.FullPath);
            var target = SftpSessionService.CombineUnixPath(parent, dlg.InputText);
            await _sftp.RenameAsync(item.FullPath, target);
            await LoadDirectoryAsync(_sftp.CurrentDirectory);
        }
        catch (Exception ex)
        {
            ShowMessage($"No se pudo renombrar:\n{ex.Message}", "Renombrar SFTP", MessageBoxImage.Error);
        }
        finally
        {
            SuppressBlurRequested?.Invoke(false);
        }
    }

    private async void CtxDelete_Click(object sender, RoutedEventArgs e)
    {
        var item = SelectedItem;
        if (item == null || !_sftp.IsConnected) return;

        SuppressBlurRequested?.Invoke(true);
        try
        {
            var kind = item.IsDirectory ? "la carpeta y todo su contenido" : "el archivo";
            var res = System.Windows.MessageBox.Show(
                Window.GetWindow(this),
                $"¿Eliminar {kind} \"{item.Name}\"?",
                "Confirmar eliminación SFTP",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (res != MessageBoxResult.Yes) return;

            FooterText.Text = $"Eliminando {item.Name}...";
            await _sftp.DeleteAsync(item.FullPath, item.IsDirectory);
            await LoadDirectoryAsync(_sftp.CurrentDirectory);
        }
        catch (Exception ex)
        {
            ShowMessage($"Error al eliminar \"{item.Name}\":\n{ex.Message}", "Eliminar SFTP", MessageBoxImage.Error);
        }
        finally
        {
            SuppressBlurRequested?.Invoke(false);
        }
    }

    private async Task OpenCertificateViewerAsync(SftpItemInfo item)
    {
        SuppressBlurRequested?.Invoke(true);
        try
        {
            FooterText.Text = $"Leyendo certificado {item.Name}...";
            var bytes = await _sftp.ReadAllBytesAsync(item.FullPath);
            var info = CertificateInspector.Parse(bytes);
            FooterText.Text = $"{item.Name} cargado";

            var viewer = new CertificateViewerDialog(item.FullPath, info)
            {
                Owner = Window.GetWindow(this)
            };
            viewer.ShowDialog();
        }
        catch (Exception ex)
        {
            FooterText.Text = "Error al leer certificado";
            ShowMessage($"No se pudo abrir el certificado \"{item.Name}\":\n{ex.Message}", "Visor de certificados", MessageBoxImage.Error);
        }
        finally
        {
            SuppressBlurRequested?.Invoke(false);
        }
    }

    private async Task OpenRemoteEditorAsync(SftpItemInfo item)
    {
        if (item.Size > 2 * 1024 * 1024)
        {
            ShowMessage("El archivo supera los 2 MB. Usá 'Descargar...' para bajarlo a tu equipo.", "Editor remoto", MessageBoxImage.Information);
            return;
        }

        SuppressBlurRequested?.Invoke(true);
        try
        {
            FooterText.Text = $"Abriendo {item.Name}...";
            var bytes = await _sftp.ReadAllBytesAsync(item.FullPath);
            var content = Encoding.UTF8.GetString(bytes);
            FooterText.Text = $"Editando {item.Name}";

            var editor = new RemoteFileEditorDialog(
                item.FullPath,
                content,
                async updatedBytes =>
                {
                    await _sftp.WriteAllBytesAsync(item.FullPath, updatedBytes);
                    await Dispatcher.InvokeAsync(async () => await LoadDirectoryAsync(_sftp.CurrentDirectory));
                })
            {
                Owner = Window.GetWindow(this)
            };
            editor.ShowDialog();
        }
        catch (Exception ex)
        {
            ShowMessage($"No se pudo abrir \"{item.Name}\":\n{ex.Message}", "Editor remoto", MessageBoxImage.Error);
        }
        finally
        {
            SuppressBlurRequested?.Invoke(false);
        }
    }

    private void ShowMessage(string message, string title, MessageBoxImage icon)
    {
        SuppressBlurRequested?.Invoke(true);
        try
        {
            System.Windows.MessageBox.Show(Window.GetWindow(this), message, title, MessageBoxButton.OK, icon);
        }
        finally
        {
            SuppressBlurRequested?.Invoke(false);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _sftp.Dispose();
    }
}
