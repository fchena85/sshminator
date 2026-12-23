using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using SSHminator.App.Interop;
using SSHminator.Core.Models;
using SSHminator.Core.Security;
using SSHminator.Core.Services;

namespace SSHminator.App.Views;

public partial class ConnectionDialog : Window
{
    private static readonly string[] Palette =
    {
        "#10B981", "#38BDF8", "#A78BFA", "#F59E0B", "#F43F5E", "#22D3EE", "#E879F9", "#94A3B8"
    };

    private readonly WorkspaceData _workspace;
    private readonly ISecretProtector _protector;
    private readonly ConnectionEntry? _editing;
    private ConnectionProtocol _protocol = ConnectionProtocol.Ssh;
    private string _selectedColor = "#10B981";
    private bool _passwordVisible;
    private bool _userEditedPort;

    public ConnectionEntry ResultEntry { get; private set; } = new();
    public bool ConnectAfterSave { get; private set; }

    public ConnectionDialog(
        WorkspaceData workspace,
        ISecretProtector protector,
        ConnectionEntry? editing = null,
        string? defaultFolderId = null,
        ConnectionProtocol initialProtocol = ConnectionProtocol.Ssh)
    {
        InitializeComponent();
        _workspace = workspace;
        _protector = protector;
        _editing = editing;

        SourceInitialized += (_, _) => NativeMethods.ApplyDarkWindowChrome(new WindowInteropHelper(this).Handle);

        var choices = new List<FolderChoice> { new(null, "Raíz (sin carpeta)") };
        foreach (var f in workspace.Folders.OrderBy(x => ConnectionValidator.GetFolderPathLabel(workspace, x.Id)))
        {
            choices.Add(new FolderChoice(f.Id, ConnectionValidator.GetFolderPathLabel(workspace, f.Id)));
        }
        FolderCombo.ItemsSource = choices;

        PortBox.TextChanged += (_, _) =>
        {
            if (IsLoaded) _userEditedPort = true;
        };

        if (editing != null)
        {
            TitleText.Text = "Editar conexión";
            Title = "Editar conexión";
            _protocol = editing.Protocol;
            NameBox.Text = editing.Name;
            FolderCombo.SelectedItem = choices.FirstOrDefault(c => c.Id == editing.FolderId) ?? choices[0];
            HostBox.Text = editing.Host;
            PortBox.Text = editing.Port.ToString();
            UserBox.Text = editing.Username;
            DomainBox.Text = editing.Domain ?? string.Empty;
            NotesBox.Text = editing.Notes ?? string.Empty;
            CmdDirBox.Text = editing.CmdWorkingDirectory ?? string.Empty;
            CmdBatchBox.Text = editing.CmdStartupCommands ?? string.Empty;
            SmartSizingCheck.IsChecked = editing.RdpSmartSizing;
            ClipboardCheck.IsChecked = editing.RdpRedirectClipboard;
            IgnoreCertCheck.IsChecked = editing.RdpIgnoreCertWarnings;
            _selectedColor = string.IsNullOrWhiteSpace(editing.AccentColor) ? Palette[0] : editing.AccentColor;
            SshVersionCombo.SelectedIndex = editing.SshVersion == SshProtocolVersion.Ssh1 ? 1 : 0;

            if (_protector.TryUnprotect(editing.ProtectedPassword, out var plain, out var warn))
            {
                PassBox.Password = plain;
                PassVisibleBox.Text = plain;
            }
            else if (!string.IsNullOrEmpty(warn))
            {
                ErrorText.Text = warn;
                ErrorText.Visibility = Visibility.Visible;
            }
            _userEditedPort = true;
        }
        else
        {
            TitleText.Text = "Nueva conexión";
            Title = "Nueva conexión";
            _protocol = initialProtocol;
            _selectedColor = initialProtocol switch
            {
                ConnectionProtocol.Rdp => "#38BDF8",
                ConnectionProtocol.Cmd => "#F59E0B",
                _ => "#10B981"
            };
            FolderCombo.SelectedItem = choices.FirstOrDefault(c => c.Id == defaultFolderId) ?? choices[0];
            PortBox.Text = ConnectionEntry.GetDefaultPort(_protocol).ToString();
            SshVersionCombo.SelectedIndex = 0;
        }

        ApplyProtocolUI();
        BuildColorSwatches();
        Loaded += (_, _) => { NameBox.Focus(); NameBox.SelectAll(); };
    }

    private void SshToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_protocol == ConnectionProtocol.Ssh) return;
        _protocol = ConnectionProtocol.Ssh;
        if (!_userEditedPort || PortBox.Text is "3389" or "0")
            PortBox.Text = "22";
        if (_editing == null)
            _selectedColor = "#10B981";
        ApplyProtocolUI();
        BuildColorSwatches();
    }

    private void RdpToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_protocol == ConnectionProtocol.Rdp) return;
        _protocol = ConnectionProtocol.Rdp;
        if (!_userEditedPort || PortBox.Text is "22" or "0")
            PortBox.Text = "3389";
        if (_editing == null)
            _selectedColor = "#38BDF8";
        ApplyProtocolUI();
        BuildColorSwatches();
    }

    private void CmdToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_protocol == ConnectionProtocol.Cmd) return;
        _protocol = ConnectionProtocol.Cmd;
        if (_editing == null)
            _selectedColor = "#F59E0B";
        ApplyProtocolUI();
        BuildColorSwatches();
    }

    private void ApplyProtocolUI()
    {
        var isSsh = _protocol == ConnectionProtocol.Ssh;
        var isRdp = _protocol == ConnectionProtocol.Rdp;
        var isCmd = _protocol == ConnectionProtocol.Cmd;

        NetworkAuthPanel.Visibility = isCmd ? Visibility.Collapsed : Visibility.Visible;
        SshOptionsPanel.Visibility = isSsh ? Visibility.Visible : Visibility.Collapsed;
        RdpOptionsPanel.Visibility = isRdp ? Visibility.Visible : Visibility.Collapsed;
        CmdOptionsPanel.Visibility = isCmd ? Visibility.Visible : Visibility.Collapsed;

        var muted = new SolidColorBrush(System.Windows.Media.Color.FromRgb(143, 161, 189));

        SshToggleBtn.Background = isSsh
            ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(16, 185, 129))
            : System.Windows.Media.Brushes.Transparent;
        SshToggleBtn.Foreground = isSsh
            ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(5, 22, 16))
            : muted;

        RdpToggleBtn.Background = isRdp
            ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(56, 189, 248))
            : System.Windows.Media.Brushes.Transparent;
        RdpToggleBtn.Foreground = isRdp
            ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(6, 18, 32))
            : muted;

        CmdToggleBtn.Background = isCmd
            ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(245, 158, 11))
            : System.Windows.Media.Brushes.Transparent;
        CmdToggleBtn.Foreground = isCmd
            ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(24, 16, 4))
            : muted;

        SshToggleBtn.Template = CreateRoundedButtonTemplate(6);
        RdpToggleBtn.Template = CreateRoundedButtonTemplate(6);
        CmdToggleBtn.Template = CreateRoundedButtonTemplate(6);
    }

    private static ControlTemplate CreateRoundedButtonTemplate(double radius)
    {
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
        border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        border.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, System.Windows.HorizontalAlignment.Center);
        cp.SetValue(ContentPresenter.VerticalAlignmentProperty, System.Windows.VerticalAlignment.Center);
        border.AppendChild(cp);
        return new ControlTemplate(typeof(System.Windows.Controls.Button)) { VisualTree = border };
    }

    private void SshVersion_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (Ssh1WarningBanner == null) return;
        Ssh1WarningBanner.Visibility = SshVersionCombo.SelectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void TogglePassword_Click(object sender, RoutedEventArgs e)
    {
        _passwordVisible = !_passwordVisible;
        if (_passwordVisible)
        {
            PassVisibleBox.Text = PassBox.Password;
            PassBox.Visibility = Visibility.Collapsed;
            PassVisibleBox.Visibility = Visibility.Visible;
            PassVisibleBox.Focus();
            PassVisibleBox.CaretIndex = PassVisibleBox.Text.Length;
        }
        else
        {
            PassBox.Password = PassVisibleBox.Text;
            PassVisibleBox.Visibility = Visibility.Collapsed;
            PassBox.Visibility = Visibility.Visible;
            PassBox.Focus();
        }
    }

    private void BuildColorSwatches()
    {
        ColorPanel.Children.Clear();
        foreach (var hex in Palette)
        {
            var isSelected = string.Equals(hex, _selectedColor, StringComparison.OrdinalIgnoreCase);
            var btn = new System.Windows.Controls.Button
            {
                Width = 24,
                Height = 24,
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
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(12));
        border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        border.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        border.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        return new ControlTemplate(typeof(System.Windows.Controls.Button)) { VisualTree = border };
    }

    private void SaveOnly_Click(object sender, RoutedEventArgs e)
    {
        ConnectAfterSave = false;
        TryCommit();
    }

    private void SaveAndConnect_Click(object sender, RoutedEventArgs e)
    {
        ConnectAfterSave = true;
        TryCommit();
    }

    private void TryCommit()
    {
        int port = 0;
        if (_protocol != ConnectionProtocol.Cmd && !int.TryParse(PortBox.Text.Trim(), out port))
        {
            ShowError("El puerto debe ser un número entero entre 1 y 65535.");
            return;
        }

        var password = _passwordVisible ? PassVisibleBox.Text : PassBox.Password;
        var entry = _editing ?? new ConnectionEntry();

        entry.Name = NameBox.Text.Trim();
        entry.FolderId = (FolderCombo.SelectedItem as FolderChoice)?.Id;
        entry.Protocol = _protocol;
        entry.Host = _protocol == ConnectionProtocol.Cmd ? "localhost" : HostBox.Text.Trim();
        entry.Port = _protocol == ConnectionProtocol.Cmd ? 0 : port;
        entry.Username = _protocol == ConnectionProtocol.Cmd ? Environment.UserName : UserBox.Text.Trim();
        entry.Domain = string.IsNullOrWhiteSpace(DomainBox.Text) ? null : DomainBox.Text.Trim();
        entry.ProtectedPassword = _protocol == ConnectionProtocol.Cmd || string.IsNullOrEmpty(password)
            ? null
            : _protector.Protect(password);
        entry.SshVersion = SshVersionCombo.SelectedIndex == 1 ? SshProtocolVersion.Ssh1 : SshProtocolVersion.Ssh2;
        entry.AccentColor = _selectedColor;
        entry.Notes = string.IsNullOrWhiteSpace(NotesBox.Text) ? null : NotesBox.Text.Trim();
        entry.CmdWorkingDirectory = string.IsNullOrWhiteSpace(CmdDirBox.Text) ? null : CmdDirBox.Text.Trim();
        entry.CmdStartupCommands = string.IsNullOrWhiteSpace(CmdBatchBox.Text) ? null : CmdBatchBox.Text;
        entry.RdpSmartSizing = SmartSizingCheck.IsChecked == true;
        entry.RdpRedirectClipboard = ClipboardCheck.IsChecked == true;
        entry.RdpIgnoreCertWarnings = IgnoreCertCheck.IsChecked == true;
        entry.UpdatedAt = DateTimeOffset.UtcNow;

        var (ok, err) = ConnectionValidator.ValidateConnection(entry);
        if (!ok)
        {
            ShowError(err ?? "Datos inválidos.");
            return;
        }

        ResultEntry = entry;
        DialogResult = true;
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
