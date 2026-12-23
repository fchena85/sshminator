using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using SSHminator.Core.Models;
using SSHminator.Core.Security;
using SSHminator.Core.SSH;
using SSHminator.Desktop.Views;

namespace SSHminator.Desktop.Controls;

public partial class SftpBrowserControl : UserControl, IDisposable
{
    public sealed class SftpRowItem
    {
        public SftpRowItem(SftpItemInfo info)
        {
            Info = info;
            Icon = info.IsDirectory ? "📁" : (CertificateInspector.IsCertificateFileName(info.Name) ? "🔐" : "📄");
            Name = info.Name;
            SizeDisplay = info.IsDirectory ? "<DIR>" : FormatBytes(info.Size);
            ModifiedDisplay = info.LastWriteTime.ToString("yyyy-MM-dd HH:mm");
        }

        public SftpItemInfo Info { get; }
        public string Icon { get; }
        public string Name { get; }
        public string SizeDisplay { get; }
        public string ModifiedDisplay { get; }

        private static string FormatBytes(long bytes)
        {
            if (bytes < 1024) return $"{bytes} B";
            if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
            if (bytes < 1024L * 1024 * 1024) return $"{bytes / (1024.0 * 1024):F1} MB";
            return $"{bytes / (1024.0 * 1024 * 1024):F2} GB";
        }
    }

    private readonly SftpSessionService _sftp = new();
    private string _currentPath = "/";

    public event Action? CloseRequested;

    public SftpBrowserControl()
    {
        InitializeComponent();

        BtnRefresh.Click += async (_, _) => await LoadDirectoryAsync(_currentPath);
        BtnUp.Click += async (_, _) => await LoadDirectoryAsync(SftpSessionService.GetParentUnixPath(_currentPath));
        BtnGoPath.Click += async (_, _) => await LoadDirectoryAsync(TxtPath.Text);
        TxtPath.KeyDown += async (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                await LoadDirectoryAsync(TxtPath.Text);
                e.Handled = true;
            }
        };

        BtnNewFolder.Click += async (_, _) => await CreateFolderAsync();
        BtnUpload.Click += async (_, _) => await UploadFilesAsync();
        BtnCloseSftp.Click += (_, _) => CloseRequested?.Invoke();

        FileList.DoubleTapped += async (_, _) => await HandleDoubleTapAsync();
        MenuDownload.Click += async (_, _) => await DownloadSelectedAsync();
        MenuEdit.Click += async (_, _) => await EditSelectedAsync();
        MenuViewCert.Click += async (_, _) => await ViewCertSelectedAsync();
        MenuRename.Click += async (_, _) => await RenameSelectedAsync();
        MenuDelete.Click += async (_, _) => await DeleteSelectedAsync();

        ItemContextMenu.Opening += (_, _) =>
        {
            var row = FileList.SelectedItem as SftpRowItem;
            var hasRow = row is not null;
            var isFile = hasRow && !row!.Info.IsDirectory;
            MenuDownload.IsEnabled = isFile;
            MenuEdit.IsEnabled = isFile;
            MenuViewCert.IsEnabled = isFile && CertificateInspector.IsCertificateFileName(row!.Info.Name);
            MenuRename.IsEnabled = hasRow;
            MenuDelete.IsEnabled = hasRow;
        };
    }

    public async Task ConnectAndBrowseAsync(ConnectionEntry entry, string password)
    {
        SetStatus($"Conectando SFTP a {entry.Host}...");
        try
        {
            await _sftp.ConnectAsync(entry, password);
            _currentPath = string.IsNullOrWhiteSpace(_sftp.CurrentDirectory) ? "/" : _sftp.CurrentDirectory;
            await LoadDirectoryAsync(_currentPath);
        }
        catch (Exception ex)
        {
            SetStatus($"Error SFTP: {ex.Message}");
        }
    }

    private async Task LoadDirectoryAsync(string? path)
    {
        if (!_sftp.IsConnected) return;
        try
        {
            SetStatus("Listando directorio...");
            var items = await _sftp.ListDirectoryAsync(path);
            if (!string.IsNullOrWhiteSpace(path))
                _currentPath = path.Trim();
            else
                _currentPath = _sftp.CurrentDirectory;

            TxtPath.Text = _currentPath;
            var rows = items.Select(i => new SftpRowItem(i)).ToList();
            FileList.ItemsSource = rows;
            SetStatus($"{rows.Count} elementos en {_currentPath}");
        }
        catch (Exception ex)
        {
            SetStatus($"Error: {ex.Message}");
        }
    }

    private async Task HandleDoubleTapAsync()
    {
        if (FileList.SelectedItem is not SftpRowItem row) return;
        if (row.Info.IsDirectory)
        {
            await LoadDirectoryAsync(row.Info.FullPath);
        }
        else if (CertificateInspector.IsCertificateFileName(row.Info.Name))
        {
            await ViewCertSelectedAsync();
        }
        else
        {
            await EditSelectedAsync();
        }
    }

    private async Task CreateFolderAsync()
    {
        var owner = TopLevel.GetTopLevel(this) as Window;
        if (owner is null) return;

        var dialog = new InputPromptDialog("Nueva carpeta SFTP", "Nombre de la carpeta:");
        var name = await dialog.ShowDialog<string?>(owner);
        if (string.IsNullOrWhiteSpace(name)) return;

        try
        {
            var target = SftpSessionService.CombineUnixPath(_currentPath, name.Trim());
            await _sftp.CreateDirectoryAsync(target);
            await LoadDirectoryAsync(_currentPath);
        }
        catch (Exception ex)
        {
            SetStatus($"Error al crear carpeta: {ex.Message}");
        }
    }

    private async Task UploadFilesAsync()
    {
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null) return;

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Subir archivos por SFTP",
            AllowMultiple = true
        });
        if (files.Count == 0) return;

        TransferProgress.IsVisible = true;
        foreach (var file in files)
        {
            var localPath = file.TryGetLocalPath();
            if (string.IsNullOrWhiteSpace(localPath)) continue;
            var remotePath = SftpSessionService.CombineUnixPath(_currentPath, Path.GetFileName(localPath));
            try
            {
                await _sftp.UploadFileAsync(localPath, remotePath, (pct, _, _) =>
                {
                    Dispatcher.UIThread.Post(() =>
                    {
                        TransferProgress.Value = pct;
                        SetStatus($"Subiendo {Path.GetFileName(localPath)}: {pct}%");
                    });
                });
            }
            catch (Exception ex)
            {
                SetStatus($"Error al subir {Path.GetFileName(localPath)}: {ex.Message}");
            }
        }

        TransferProgress.IsVisible = false;
        await LoadDirectoryAsync(_currentPath);
    }

    private async Task DownloadSelectedAsync()
    {
        if (FileList.SelectedItem is not SftpRowItem row || row.Info.IsDirectory) return;
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null) return;

        var saveFile = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Descargar archivo",
            SuggestedFileName = row.Info.Name
        });
        var localPath = saveFile?.TryGetLocalPath();
        if (string.IsNullOrWhiteSpace(localPath)) return;

        TransferProgress.IsVisible = true;
        try
        {
            await _sftp.DownloadFileAsync(row.Info.FullPath, localPath, row.Info.Size, (pct, _, _) =>
            {
                Dispatcher.UIThread.Post(() =>
                {
                    TransferProgress.Value = pct;
                    SetStatus($"Descargando {row.Info.Name}: {pct}%");
                });
            });
            SetStatus($"Descargado: {row.Info.Name}");
        }
        catch (Exception ex)
        {
            SetStatus($"Error al descargar: {ex.Message}");
        }
        finally
        {
            TransferProgress.IsVisible = false;
        }
    }

    private async Task EditSelectedAsync()
    {
        if (FileList.SelectedItem is not SftpRowItem row || row.Info.IsDirectory) return;
        var owner = TopLevel.GetTopLevel(this) as Window;
        if (owner is null) return;

        try
        {
            SetStatus($"Leyendo {row.Info.Name}...");
            var bytes = await _sftp.ReadAllBytesAsync(row.Info.FullPath);
            var text = Encoding.UTF8.GetString(bytes);

            var editor = new RemoteFileEditorDialog(row.Info.FullPath, text, async updatedText =>
            {
                await _sftp.WriteAllBytesAsync(row.Info.FullPath, Encoding.UTF8.GetBytes(updatedText));
            });
            await editor.ShowDialog(owner);
            await LoadDirectoryAsync(_currentPath);
        }
        catch (Exception ex)
        {
            SetStatus($"Error al editar {row.Info.Name}: {ex.Message}");
        }
    }

    private async Task ViewCertSelectedAsync()
    {
        if (FileList.SelectedItem is not SftpRowItem row || row.Info.IsDirectory) return;
        var owner = TopLevel.GetTopLevel(this) as Window;
        if (owner is null) return;

        try
        {
            SetStatus($"Inspeccionando certificado {row.Info.Name}...");
            var bytes = await _sftp.ReadAllBytesAsync(row.Info.FullPath);
            var certInfo = CertificateInspector.Parse(bytes);
            var viewer = new CertificateViewerDialog(row.Info.Name, certInfo);
            await viewer.ShowDialog(owner);
            SetStatus($"Certificado inspeccionado: {row.Info.Name}");
        }
        catch (Exception ex)
        {
            SetStatus($"Error al leer certificado: {ex.Message}");
        }
    }

    private async Task RenameSelectedAsync()
    {
        if (FileList.SelectedItem is not SftpRowItem row) return;
        var owner = TopLevel.GetTopLevel(this) as Window;
        if (owner is null) return;

        var dialog = new InputPromptDialog("Renombrar", "Nuevo nombre:", row.Info.Name);
        var newName = await dialog.ShowDialog<string?>(owner);
        if (string.IsNullOrWhiteSpace(newName) || newName == row.Info.Name) return;

        try
        {
            var dest = SftpSessionService.CombineUnixPath(_currentPath, newName.Trim());
            await _sftp.RenameAsync(row.Info.FullPath, dest);
            await LoadDirectoryAsync(_currentPath);
        }
        catch (Exception ex)
        {
            SetStatus($"Error al renombrar: {ex.Message}");
        }
    }

    private async Task DeleteSelectedAsync()
    {
        if (FileList.SelectedItem is not SftpRowItem row) return;
        try
        {
            await _sftp.DeleteAsync(row.Info.FullPath, row.Info.IsDirectory);
            await LoadDirectoryAsync(_currentPath);
        }
        catch (Exception ex)
        {
            SetStatus($"Error al eliminar: {ex.Message}");
        }
    }

    private void SetStatus(string msg) => TxtStatus.Text = msg;

    public void Dispose()
    {
        _sftp.Dispose();
    }
}
