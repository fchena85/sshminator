using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Threading;
using SSHminator.Core.Models;
using SSHminator.Core.SSH;
using SSHminator.Desktop.Services;

namespace SSHminator.Desktop.Controls;

public partial class LocalShellControl : UserControl, IDisposable
{
    private readonly ConnectionEntry _entry;
    private readonly UnixShellSession _shell = new();

    public LocalShellControl(ConnectionEntry entry, AppSettings settings)
    {
        InitializeComponent();
        _entry = entry;

        TxtShellInfo.Text = $"Shell local ({UnixShellSession.DetectDefaultShell()})";
        BtnRunCommands.IsVisible = !string.IsNullOrWhiteSpace(entry.CmdStartupCommands);
        ApplyTheme(settings);

        Terminal.InputSubmitted += text => _shell.Send(text);
        _shell.DataReceived += chunk =>
        {
            var colored = AnsiSyntaxHighlighter.HighlightIfPlain(chunk);
            Terminal.AppendText(colored);
        };
        _shell.Exited += code =>
        {
            Dispatcher.UIThread.Post(() =>
                Terminal.AppendText($"\r\n\x1b[33m[Shell finalizó con código {code?.ToString() ?? "?"}]\x1b[0m\r\n"));
        };

        BtnRunCommands.Click += (_, _) => _shell.SendStartupCommands(_entry.CmdStartupCommands);
        BtnClear.Click += (_, _) => Terminal.Clear();
    }

    public void ApplyTheme(AppSettings settings)
    {
        Terminal.ApplyTheme(settings.TerminalThemeId, settings.TerminalFontFamily, settings.TerminalFontSize);
    }

    public async Task StartAsync()
    {
        await _shell.StartAsync(_entry.CmdStartupCommands);
        Terminal.Focus();
    }

    public async Task ReconnectAsync()
    {
        Terminal.Clear();
        await StartAsync();
    }

    public void Dispose()
    {
        _shell.Dispose();
    }
}
