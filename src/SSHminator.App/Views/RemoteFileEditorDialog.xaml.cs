using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using SSHminator.App.Interop;

namespace SSHminator.App.Views;

public partial class RemoteFileEditorDialog : Window
{
    private readonly string _remotePath;
    private readonly Func<byte[], Task> _saveCallback;
    private bool _dirty;

    public RemoteFileEditorDialog(string remotePath, string initialContent, Func<byte[], Task> saveCallback)
    {
        InitializeComponent();
        _remotePath = remotePath;
        _saveCallback = saveCallback;

        SourceInitialized += (_, _) => NativeMethods.ApplyDarkWindowChrome(new WindowInteropHelper(this).Handle);

        Title = $"Editar: {System.IO.Path.GetFileName(remotePath)}";
        RemotePathText.Text = remotePath;
        EditorBox.Text = initialContent;
        _dirty = false;
        StatusText.Text = $"{initialContent.Length} caracteres · UTF-8";

        PreviewKeyDown += async (_, e) =>
        {
            if (e.Key == Key.S && (Keyboard.Modifiers & ModifierKeys.Control) != 0)
            {
                e.Handled = true;
                await SaveAsync();
            }
        };

        Loaded += (_, _) => EditorBox.Focus();
    }

    private void EditorBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        if (!IsLoaded) return;
        _dirty = true;
        StatusText.Text = "Modificado (sin guardar)";
    }

    private async void Save_Click(object sender, RoutedEventArgs e) => await SaveAsync();

    private async Task SaveAsync()
    {
        SaveBtn.IsEnabled = false;
        StatusText.Text = "Guardando en el servidor...";
        try
        {
            var bytes = new UTF8Encoding(false).GetBytes(EditorBox.Text);
            await _saveCallback(bytes);
            _dirty = false;
            StatusText.Text = $"Guardado correctamente ({DateTime.Now:HH:mm:ss})";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Error al guardar: {ex.Message}";
            System.Windows.MessageBox.Show(this, $"No se pudo guardar el archivo:\n{ex.Message}", "Error SFTP",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            SaveBtn.IsEnabled = true;
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        if (_dirty)
        {
            var res = System.Windows.MessageBox.Show(
                this,
                "Tenés cambios sin guardar. ¿Cerrar de todas formas?",
                "Cambios sin guardar",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (res != MessageBoxResult.Yes) return;
        }
        Close();
    }
}
