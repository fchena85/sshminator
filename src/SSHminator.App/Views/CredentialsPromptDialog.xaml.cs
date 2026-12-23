using System.Windows;
using System.Windows.Interop;
using SSHminator.App.Interop;
using SSHminator.Core.Models;

namespace SSHminator.App.Views;

public partial class CredentialsPromptDialog : Window
{
    private bool _passwordVisible;

    public string EnteredUsername { get; private set; } = string.Empty;
    public string EnteredPassword { get; private set; } = string.Empty;
    public bool SaveToProfile => SaveCredentialsCheck.IsChecked == true;

    public CredentialsPromptDialog(ConnectionEntry entry, string? initialPassword = null)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => NativeMethods.ApplyDarkWindowChrome(new WindowInteropHelper(this).Handle);

        var proto = entry.Protocol == ConnectionProtocol.Rdp ? "RDP" : "SSH";
        TitleText.Text = $"Credenciales {proto} · {entry.Name}";
        TargetText.Text = $"Ingresá usuario y password para conectar a {entry.Host}:{entry.Port}.";

        UserBox.Text = entry.Username ?? string.Empty;
        if (!string.IsNullOrEmpty(initialPassword))
        {
            PassBox.Password = initialPassword;
            PassVisibleBox.Text = initialPassword;
        }

        Loaded += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(UserBox.Text))
            {
                UserBox.Focus();
            }
            else
            {
                PassBox.Focus();
            }
        };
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

    private void Connect_Click(object sender, RoutedEventArgs e)
    {
        var user = UserBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(user))
        {
            ErrorText.Text = "Ingresá un usuario para continuar.";
            ErrorText.Visibility = Visibility.Visible;
            UserBox.Focus();
            return;
        }

        EnteredUsername = user;
        EnteredPassword = _passwordVisible ? PassVisibleBox.Text : PassBox.Password;
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
