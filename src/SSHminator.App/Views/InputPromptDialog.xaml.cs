using System.Windows;
using System.Windows.Interop;
using SSHminator.App.Interop;

namespace SSHminator.App.Views;

public partial class InputPromptDialog : Window
{
    public string InputText => InputBox.Text.Trim();

    public InputPromptDialog(string title, string prompt, string initialValue = "")
    {
        InitializeComponent();
        SourceInitialized += (_, _) => NativeMethods.ApplyDarkWindowChrome(new WindowInteropHelper(this).Handle);

        Title = title;
        PromptLabel.Text = prompt;
        InputBox.Text = initialValue;

        Loaded += (_, _) =>
        {
            InputBox.Focus();
            InputBox.SelectAll();
        };
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(InputBox.Text)) return;
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
