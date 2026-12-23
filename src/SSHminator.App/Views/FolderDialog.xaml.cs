using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using SSHminator.App.Interop;
using SSHminator.Core.Models;
using SSHminator.Core.Services;

namespace SSHminator.App.Views;

public sealed record FolderChoice(string? Id, string Label)
{
    public override string ToString() => Label;
}

public partial class FolderDialog : Window
{
    private static readonly string[] Palette =
    {
        "#38BDF8", "#10B981", "#A78BFA", "#F59E0B", "#F43F5E", "#22D3EE", "#FB7185", "#94A3B8"
    };

    private readonly WorkspaceData _workspace;
    private readonly ConnectionFolder? _editing;
    private string _selectedColor = "#38BDF8";

    public ConnectionFolder ResultFolder { get; private set; } = new();

    public FolderDialog(WorkspaceData workspace, ConnectionFolder? editing = null, string? defaultParentId = null)
    {
        InitializeComponent();
        _workspace = workspace;
        _editing = editing;

        SourceInitialized += (_, _) => NativeMethods.ApplyDarkWindowChrome(new WindowInteropHelper(this).Handle);

        var choices = new List<FolderChoice> { new(null, "Raíz (sin carpeta padre)") };
        foreach (var f in workspace.Folders.OrderBy(x => ConnectionValidator.GetFolderPathLabel(workspace, x.Id)))
        {
            if (editing != null && ConnectionValidator.WouldCreateCycle(workspace, editing.Id, f.Id))
                continue;
            choices.Add(new FolderChoice(f.Id, ConnectionValidator.GetFolderPathLabel(workspace, f.Id)));
        }
        ParentCombo.ItemsSource = choices;

        if (editing != null)
        {
            TitleText.Text = "Editar carpeta";
            Title = "Editar carpeta";
            NameBox.Text = editing.Name;
            ParentCombo.SelectedItem = choices.FirstOrDefault(c => c.Id == editing.ParentFolderId) ?? choices[0];
            _selectedColor = string.IsNullOrWhiteSpace(editing.AccentColor) ? Palette[0] : editing.AccentColor;
        }
        else
        {
            TitleText.Text = "Nueva carpeta";
            Title = "Nueva carpeta";
            ParentCombo.SelectedItem = choices.FirstOrDefault(c => c.Id == defaultParentId) ?? choices[0];
        }

        BuildColorSwatches();
        Loaded += (_, _) => { NameBox.Focus(); NameBox.SelectAll(); };
    }

    private void BuildColorSwatches()
    {
        ColorPanel.Children.Clear();
        foreach (var hex in Palette)
        {
            var isSelected = string.Equals(hex, _selectedColor, StringComparison.OrdinalIgnoreCase);
            var btn = new System.Windows.Controls.Button
            {
                Width = 26,
                Height = 26,
                Margin = new Thickness(0, 0, 8, 0),
                Cursor = System.Windows.Input.Cursors.Hand,
                Tag = hex,
                Background = new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex)),
                BorderBrush = isSelected ? System.Windows.Media.Brushes.White : System.Windows.Media.Brushes.Transparent,
                BorderThickness = new Thickness(isSelected ? 2 : 0),
                Template = CreateSwatchTemplate()
            };
            btn.Click += (_, _) =>
            {
                _selectedColor = (string)btn.Tag;
                BuildColorSwatches();
            };
            ColorPanel.Children.Add(btn);
        }
    }

    private static ControlTemplate CreateSwatchTemplate()
    {
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(13));
        border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        border.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        border.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        return new ControlTemplate(typeof(System.Windows.Controls.Button)) { VisualTree = border };
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var name = NameBox.Text.Trim();
        var (ok, err) = ConnectionValidator.ValidateFolderName(name);
        if (!ok)
        {
            ErrorText.Text = err;
            ErrorText.Visibility = Visibility.Visible;
            return;
        }

        var parentId = (ParentCombo.SelectedItem as FolderChoice)?.Id;
        if (_editing != null)
        {
            _editing.Name = name;
            _editing.ParentFolderId = parentId;
            _editing.AccentColor = _selectedColor;
            ResultFolder = _editing;
        }
        else
        {
            ResultFolder = new ConnectionFolder
            {
                Name = name,
                ParentFolderId = parentId,
                AccentColor = _selectedColor,
                SortOrder = _workspace.Folders.Count
            };
        }

        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
