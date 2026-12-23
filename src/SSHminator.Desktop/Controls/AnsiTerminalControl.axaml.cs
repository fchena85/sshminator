using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using SSHminator.Core.Models;

namespace SSHminator.Desktop.Controls;

public partial class AnsiTerminalControl : UserControl
{
    private const int MaxRuns = 1800;

    private static readonly Regex OscRegex = new(@"\x1B\][^\x07\x1B]*(?:\x07|\x1B\\)", RegexOptions.Compiled);
    private static readonly Regex TokenRegex = new(@"\x1B\[([0-9;?]*?)([@-~])", RegexOptions.Compiled);

    private TerminalThemePreset _theme = TerminalThemes.Resolve(TerminalThemes.Presets[0].Id);
    private IBrush _currentFg;
    private IBrush? _currentBg;
    private bool _bold;

    public event Action<string>? InputSubmitted;
    public event Action<uint, uint>? TerminalResized;

    public AnsiTerminalControl()
    {
        InitializeComponent();

        _currentFg = Brush.Parse(_theme.Foreground);

        AddHandler(KeyDownEvent, OnTerminalKeyDown, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        AddHandler(TextInputEvent, OnTerminalTextInput, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        OutputBlock.PointerReleased += OnOutputPointerReleased;
        OutputBlock.PointerPressed += OnOutputPointerPressed;
        PointerPressed += (_, _) => Focus();
        SizeChanged += (_, _) => NotifyResize();
    }

    public void ApplyTheme(string? themeId, string? fontFamily, double fontSize)
    {
        _theme = TerminalThemes.Resolve(themeId);
        RootBorder.Background = Brush.Parse(_theme.Background);
        OutputBlock.Foreground = Brush.Parse(_theme.Foreground);
        OutputBlock.SelectionBrush = Brush.Parse(_theme.SelectionBackground);
        _currentFg = Brush.Parse(_theme.Foreground);
        _currentBg = null;

        if (!string.IsNullOrWhiteSpace(fontFamily))
        {
            OutputBlock.FontFamily = new FontFamily($"{fontFamily}, JetBrains Mono, Menlo, DejaVu Sans Mono, monospace");
        }
        OutputBlock.FontSize = Math.Clamp(fontSize, 10, 24);
        NotifyResize();
    }

    public void Clear()
    {
        Dispatcher.UIThread.Post(() =>
        {
            OutputBlock.Inlines?.Clear();
            _currentFg = Brush.Parse(_theme.Foreground);
            _currentBg = null;
            _bold = false;
        });
    }

    public void AppendText(string text)
    {
        if (string.IsNullOrEmpty(text)) return;

        // Strip OSC sequences (window title, etc.) and normalize BEL
        var cleaned = OscRegex.Replace(text, string.Empty).Replace("\a", string.Empty);

        Dispatcher.UIThread.Post(() =>
        {
            var inlines = OutputBlock.Inlines ??= new InlineCollection();
            int idx = 0;

            foreach (Match m in TokenRegex.Matches(cleaned))
            {
                if (m.Index > idx)
                {
                    AppendStyledSegment(inlines, cleaned.Substring(idx, m.Index - idx));
                }

                var paramStr = m.Groups[1].Value;
                var cmd = m.Groups[2].Value;
                if (cmd == "m")
                {
                    ApplySgr(paramStr);
                }
                else if (cmd is "J" && paramStr == "2")
                {
                    inlines.Clear();
                }

                idx = m.Index + m.Length;
            }

            if (idx < cleaned.Length)
            {
                AppendStyledSegment(inlines, cleaned.Substring(idx));
            }

            while (inlines.Count > MaxRuns)
            {
                inlines.RemoveAt(0);
            }

            TerminalScroll.ScrollToEnd();
        });
    }

    private void AppendStyledSegment(InlineCollection inlines, string segment)
    {
        if (string.IsNullOrEmpty(segment)) return;

        // Strip lone ESC or backspace control chars cleanly
        var sb = new StringBuilder(segment.Length);
        foreach (var ch in segment)
        {
            if (ch == '\r') continue;
            if (ch == '\b')
            {
                if (sb.Length > 0) sb.Length--;
                continue;
            }
            if (ch == '\x1B') continue;
            sb.Append(ch);
        }

        var finalStr = sb.ToString();
        if (finalStr.Length == 0) return;

        var run = new Run(finalStr)
        {
            Foreground = _currentFg,
            FontWeight = _bold ? FontWeight.SemiBold : FontWeight.Normal
        };
        if (_currentBg is not null)
            run.Background = _currentBg;

        inlines.Add(run);
    }

    private void ApplySgr(string paramStr)
    {
        if (string.IsNullOrEmpty(paramStr))
        {
            ResetSgr();
            return;
        }

        var parts = paramStr.Split(';', StringSplitOptions.RemoveEmptyEntries);
        foreach (var part in parts)
        {
            if (!int.TryParse(part, out var code)) continue;
            switch (code)
            {
                case 0:
                    ResetSgr();
                    break;
                case 1:
                    _bold = true;
                    break;
                case 22:
                    _bold = false;
                    break;
                case 39:
                    _currentFg = Brush.Parse(_theme.Foreground);
                    break;
                case 49:
                    _currentBg = null;
                    break;
                case >= 30 and <= 37:
                    _currentFg = MapAnsiColor(code - 30, bright: _bold);
                    break;
                case >= 90 and <= 97:
                    _currentFg = MapAnsiColor(code - 90, bright: true);
                    break;
                case >= 40 and <= 47:
                    _currentBg = MapAnsiColor(code - 40, bright: false);
                    break;
                case >= 100 and <= 107:
                    _currentBg = MapAnsiColor(code - 100, bright: true);
                    break;
            }
        }
    }

    private void ResetSgr()
    {
        _currentFg = Brush.Parse(_theme.Foreground);
        _currentBg = null;
        _bold = false;
    }

    private IBrush MapAnsiColor(int index, bool bright)
    {
        var hex = (index, bright) switch
        {
            (0, false) => _theme.Black,
            (1, false) => _theme.Red,
            (2, false) => _theme.Green,
            (3, false) => _theme.Yellow,
            (4, false) => _theme.Blue,
            (5, false) => _theme.Magenta,
            (6, false) => _theme.Cyan,
            (7, false) => _theme.White,
            (0, true) => _theme.BrightBlack,
            (1, true) => _theme.BrightRed,
            (2, true) => _theme.BrightGreen,
            (3, true) => _theme.BrightYellow,
            (4, true) => _theme.BrightBlue,
            (5, true) => _theme.BrightMagenta,
            (6, true) => _theme.BrightCyan,
            (7, true) => _theme.BrightWhite,
            _ => _theme.Foreground
        };
        return Brush.Parse(hex);
    }

    private void OnTerminalTextInput(object? sender, TextInputEventArgs e)
    {
        if (string.IsNullOrEmpty(e.Text)) return;
        InputSubmitted?.Invoke(e.Text);
        e.Handled = true;
    }

    private async void OnTerminalKeyDown(object? sender, KeyEventArgs e)
    {
        var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);

        if (ctrl && e.Key == Key.V || (ctrl && shift && e.Key == Key.V))
        {
            await PasteFromClipboardAsync();
            e.Handled = true;
            return;
        }

        if (ctrl && shift && e.Key == Key.C)
        {
            await CopySelectionAsync();
            e.Handled = true;
            return;
        }

        if (ctrl && e.Key >= Key.A && e.Key <= Key.Z)
        {
            var ctrlChar = (char)(e.Key - Key.A + 1);
            InputSubmitted?.Invoke(ctrlChar.ToString());
            e.Handled = true;
            return;
        }

        string? seq = e.Key switch
        {
            Key.Enter => "\r",
            Key.Back => "\x7f",
            Key.Tab => "\t",
            Key.Escape => "\x1b",
            Key.Up => "\x1b[A",
            Key.Down => "\x1b[B",
            Key.Right => "\x1b[C",
            Key.Left => "\x1b[D",
            Key.Home => "\x1b[H",
            Key.End => "\x1b[F",
            Key.Delete => "\x1b[3~",
            Key.PageUp => "\x1b[5~",
            Key.PageDown => "\x1b[6~",
            _ => null
        };

        if (seq is not null)
        {
            InputSubmitted?.Invoke(seq);
            e.Handled = true;
        }
    }

    private async void OnOutputPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (e.InitialPressMouseButton == MouseButton.Left)
        {
            await CopySelectionAsync();
        }
    }

    private async void OnOutputPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        Focus();
        if (e.GetCurrentPoint(OutputBlock).Properties.IsRightButtonPressed)
        {
            e.Handled = true;
            await PasteFromClipboardAsync();
        }
    }

    public async System.Threading.Tasks.Task CopySelectionAsync()
    {
        var selected = OutputBlock.SelectedText;
        if (string.IsNullOrEmpty(selected)) return;
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is not null)
        {
            await clipboard.SetTextAsync(selected);
        }
    }

    public async System.Threading.Tasks.Task PasteFromClipboardAsync()
    {
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is null) return;
        var text = await clipboard.GetTextAsync();
        if (!string.IsNullOrEmpty(text))
        {
            InputSubmitted?.Invoke(text.Replace("\r\n", "\r").Replace("\n", "\r"));
        }
    }

    private void NotifyResize()
    {
        var charW = Math.Max(6.0, OutputBlock.FontSize * 0.6);
        var lineH = Math.Max(12.0, OutputBlock.FontSize * 1.35);
        var cols = (uint)Math.Max(40, (int)(Bounds.Width / charW));
        var rows = (uint)Math.Max(15, (int)(Bounds.Height / lineH));
        TerminalResized?.Invoke(cols, rows);
    }
}
