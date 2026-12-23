using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using SSHminator.App.Interop;
using SSHminator.App.Services;
using SSHminator.Core.Models;

namespace SSHminator.App.Views;

public partial class SettingsDialog : Window
{
    private readonly AppSettings _settings;
    private readonly Action<string> _exportAction;
    private readonly Action<string> _importAction;

    public bool Saved { get; private set; }

    public SettingsDialog(AppSettings settings, Action<string> exportAction, Action<string> importAction)
    {
        InitializeComponent();
        _settings = settings;
        _exportAction = exportAction;
        _importAction = importAction;

        SourceInitialized += (_, _) => NativeMethods.ApplyDarkWindowChrome(new WindowInteropHelper(this).Handle);

        HotkeyBox.Text = settings.Hotkey;
        HideOnBlurCheck.IsChecked = settings.HideOnBlur;
        StartMinimizedCheck.IsChecked = settings.StartMinimizedToTray;
        HeightSlider.Value = Math.Round(settings.WindowHeightPercent * 100);
        WidthSlider.Value = Math.Round(settings.WindowWidthPercent * 100);
        OpacitySlider.Value = Math.Round(settings.WindowOpacity * 100);

        ThemeCombo.ItemsSource = TerminalThemes.Presets;
        ThemeCombo.SelectedItem = TerminalThemes.Resolve(settings.TerminalThemeId);

        FontPresetCombo.ItemsSource = TerminalThemes.FontPresets;
        var matchedFont = TerminalThemes.FontPresets.FirstOrDefault(f =>
            string.Equals(f, settings.TerminalFontFamily, StringComparison.OrdinalIgnoreCase));
        if (matchedFont != null) FontPresetCombo.SelectedItem = matchedFont;

        FontFamilyBox.Text = settings.TerminalFontFamily;
        FontSizeBox.Text = settings.TerminalFontSize.ToString();
        SyntaxHighlightCheck.IsChecked = settings.EnableSshSyntaxHighlight;
        ConfirmCloseCheck.IsChecked = settings.ConfirmBeforeClosingActiveTabs;
        DpapiCheck.IsChecked = settings.ProtectPasswordsWithDpapi;

        var modeLabel = PortablePaths.IsPortableMode ? "(Modo Portable activo)" : "(Respaldo LocalAppData)";
        DataPathText.Text = $"{PortablePaths.DataDirectory}  {modeLabel}";
        UpdateSliderLabels();
    }

    private void FontPresetCombo_Changed(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (IsLoaded && FontPresetCombo.SelectedItem is string font)
            FontFamilyBox.Text = font;
    }

    private void HotkeyBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;

        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
        {
            return;
        }

        var parts = new List<string>();
        if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) parts.Add("Ctrl");
        if ((Keyboard.Modifiers & ModifierKeys.Alt) != 0) parts.Add("Alt");
        if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) parts.Add("Shift");
        if ((Keyboard.Modifiers & ModifierKeys.Windows) != 0) parts.Add("Win");

        parts.Add(key == Key.OemTilde ? "~" : key.ToString());
        HotkeyBox.Text = string.Join("+", parts);
    }

    private void ResetF12_Click(object sender, RoutedEventArgs e) => HotkeyBox.Text = "F12";

    private void Slider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e) => UpdateSliderLabels();

    private void UpdateSliderLabels()
    {
        if (HeightLabel != null) HeightLabel.Text = $"{Math.Round(HeightSlider.Value)}%";
        if (WidthLabel != null) WidthLabel.Text = $"{Math.Round(WidthSlider.Value)}%";
        if (OpacityLabel != null) OpacityLabel.Text = $"{Math.Round(OpacitySlider.Value)}%";
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Exportar conexiones de SSHminator",
            Filter = "JSON (*.json)|*.json",
            FileName = $"sshminator-backup-{DateTime.Now:yyyyMMdd}.json"
        };
        if (dlg.ShowDialog(this) == true)
        {
            try
            {
                _exportAction(dlg.FileName);
                System.Windows.MessageBox.Show("Exportación completada correctamente.", "SSHminator",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                ShowError($"Error al exportar: {ex.Message}");
            }
        }
    }

    private void Import_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Importar conexiones de SSHminator",
            Filter = "JSON (*.json)|*.json"
        };
        if (dlg.ShowDialog(this) == true)
        {
            try
            {
                _importAction(dlg.FileName);
            }
            catch (Exception ex)
            {
                ShowError($"Error al importar: {ex.Message}");
            }
        }
    }

    private void OpenDataFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{PortablePaths.DataDirectory}\"",
                UseShellExecute = true
            });
        }
        catch { }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!GlobalHotkeyService.TryParseHotkey(HotkeyBox.Text.Trim(), out _, out _, out var normalized))
        {
            ShowError("El atajo global no es válido. Probá con F12, Ctrl+~ o Alt+Space.");
            return;
        }

        if (!int.TryParse(FontSizeBox.Text.Trim(), out var fontSize) || fontSize is < 9 or > 28)
        {
            ShowError("El tamaño de fuente debe estar entre 9 y 28.");
            return;
        }

        _settings.Hotkey = normalized;
        _settings.HideOnBlur = HideOnBlurCheck.IsChecked == true;
        _settings.StartMinimizedToTray = StartMinimizedCheck.IsChecked == true;
        _settings.WindowHeightPercent = Math.Round(HeightSlider.Value) / 100.0;
        _settings.WindowWidthPercent = Math.Round(WidthSlider.Value) / 100.0;
        _settings.WindowOpacity = Math.Round(OpacitySlider.Value) / 100.0;
        if (ThemeCombo.SelectedItem is TerminalThemePreset selectedTheme)
            _settings.TerminalThemeId = selectedTheme.Id;

        _settings.TerminalFontFamily = string.IsNullOrWhiteSpace(FontFamilyBox.Text)
            ? "Cascadia Code, Consolas, Courier New, monospace"
            : FontFamilyBox.Text.Trim();
        _settings.TerminalFontSize = fontSize;
        _settings.EnableSshSyntaxHighlight = SyntaxHighlightCheck.IsChecked == true;
        _settings.ConfirmBeforeClosingActiveTabs = ConfirmCloseCheck.IsChecked == true;
        _settings.ProtectPasswordsWithDpapi = DpapiCheck.IsChecked == true;

        Saved = true;
        DialogResult = true;
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
