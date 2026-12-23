using System;
using System.Linq;
using Avalonia.Controls;
using SSHminator.Core.Models;

namespace SSHminator.Desktop.Views;

public partial class SettingsDialog : Window
{
    private readonly AppSettings _settings;

    public SettingsDialog() : this(new AppSettings()) { }

    public SettingsDialog(AppSettings current)
    {
        InitializeComponent();
        _settings = current;

        CmbTheme.ItemsSource = TerminalThemes.Presets.ToList();
        CmbTheme.DisplayMemberBinding = new Avalonia.Data.Binding(nameof(TerminalThemePreset.Name));
        CmbTheme.SelectedItem = TerminalThemes.Presets.FirstOrDefault(p => p.Id == current.TerminalThemeId)
                                ?? TerminalThemes.Presets[0];

        CmbFont.ItemsSource = TerminalThemes.FontPresets.ToList();
        CmbFont.SelectedItem = TerminalThemes.FontPresets.FirstOrDefault(f => f == current.TerminalFontFamily)
                               ?? TerminalThemes.FontPresets[0];

        NumFontSize.Value = (decimal)Math.Clamp(current.TerminalFontSize, 10, 24);

        BtnCancel.Click += (_, _) => Close(null);
        BtnApply.Click += (_, _) =>
        {
            var theme = CmbTheme.SelectedItem as TerminalThemePreset ?? TerminalThemes.Presets[0];
            _settings.TerminalThemeId = theme.Id;
            _settings.TerminalFontFamily = CmbFont.SelectedItem as string ?? TerminalThemes.FontPresets[0];
            _settings.TerminalFontSize = (int)Math.Round((double)(NumFontSize.Value ?? 13.5m));
            Close(_settings);
        };
    }
}
