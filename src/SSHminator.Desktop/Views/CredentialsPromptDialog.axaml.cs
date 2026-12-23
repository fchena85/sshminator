using Avalonia.Controls;
using Avalonia.Input;

namespace SSHminator.Desktop.Views;

public sealed record CredentialsResult(string Username, string Password);

public partial class CredentialsPromptDialog : Window
{
    public CredentialsPromptDialog() : this("Conexión", null) { }

    public CredentialsPromptDialog(string connectionName, string? defaultUsername)
    {
        InitializeComponent();
        TxtHeader.Text = $"Credenciales para {connectionName}";
        TxtUsername.Text = defaultUsername ?? string.Empty;

        BtnConnect.Click += (_, _) => Close(new CredentialsResult(TxtUsername.Text?.Trim() ?? string.Empty, TxtPassword.Text ?? string.Empty));
        BtnCancel.Click += (_, _) => Close(null);

        TxtPassword.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
                Close(new CredentialsResult(TxtUsername.Text?.Trim() ?? string.Empty, TxtPassword.Text ?? string.Empty));
        };
    }
}
