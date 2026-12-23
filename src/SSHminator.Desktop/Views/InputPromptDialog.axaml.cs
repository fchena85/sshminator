using Avalonia.Controls;
using Avalonia.Input;

namespace SSHminator.Desktop.Views;

public partial class InputPromptDialog : Window
{
    public InputPromptDialog() : this("Entrada", "Valor:") { }

    public InputPromptDialog(string title, string prompt, string? initialValue = null)
    {
        InitializeComponent();
        Title = title;
        TxtPrompt.Text = prompt;
        TxtInput.Text = initialValue ?? string.Empty;

        BtnOk.Click += (_, _) => Close(TxtInput.Text);
        BtnCancel.Click += (_, _) => Close(null);
        TxtInput.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) Close(TxtInput.Text);
            else if (e.Key == Key.Escape) Close(null);
        };
    }
}
