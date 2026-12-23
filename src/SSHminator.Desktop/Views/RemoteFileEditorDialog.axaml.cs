using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;

namespace SSHminator.Desktop.Views;

public partial class RemoteFileEditorDialog : Window
{
    private readonly Func<string, Task> _saveAsync;

    public RemoteFileEditorDialog() : this("/file", string.Empty, _ => Task.CompletedTask) { }

    public RemoteFileEditorDialog(string remotePath, string content, Func<string, Task> saveAsync)
    {
        InitializeComponent();
        _saveAsync = saveAsync;
        TxtPath.Text = remotePath;
        TxtContent.Text = content;

        BtnSave.Click += async (_, _) => await SaveAsync();
        BtnClose.Click += (_, _) => Close();
        KeyDown += async (_, e) =>
        {
            if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Key == Key.S)
            {
                await SaveAsync();
                e.Handled = true;
            }
        };
    }

    private async Task SaveAsync()
    {
        try
        {
            BtnSave.IsEnabled = false;
            TxtStatus.Text = "Guardando...";
            await _saveAsync(TxtContent.Text ?? string.Empty);
            TxtStatus.Text = "Guardado correctamente.";
        }
        catch (Exception ex)
        {
            TxtStatus.Text = $"Error al guardar: {ex.Message}";
        }
        finally
        {
            BtnSave.IsEnabled = true;
        }
    }
}
