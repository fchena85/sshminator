using System;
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
    private const int MaxRuns = 800;
    private const int TrimTargetRuns = 650;

    private static readonly Regex OscRegex = new(@"\x1B\][^\x07\x1B]*(?:\x07|\x1B\\)", RegexOptions.Compiled);
    private static readonly Regex TokenRegex = new(@"\x1B\[([0-9;?]*?)([@-~])", RegexOptions.Compiled);

    private TerminalThemePreset _theme = TerminalThemes.Resolve(TerminalThemes.Presets[0].Id);
    private IBrush _defaultFg = Brushes.LightGray;
    private readonly IBrush[] _ansiNormal = new IBrush[8];
    private readonly IBrush[] _ansiBright = new IBrush[8];

    private IBrush _currentFg = Brushes.LightGray;
    private IBrush? _currentBg;
    private bool _bold;

    private readonly object _pendingLock = new();
    private readonly StringBuilder _pendingText = new();
    private bool _flushScheduled;
    private uint _lastCols;
    private uint _lastRows;

    public event Action<string>? InputSubmitted;
    public event Action<uint, uint>? TerminalResized;

    public AnsiTerminalControl()
    {
        InitializeComponent();

        CacheThemeBrushes();

        AddHandler(KeyDownEvent, OnTerminalKeyDown, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        AddHandler(TextInputEvent, OnTerminalTextInput, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        OutputBlock.PointerReleased += OnOutputPointerReleased;
        OutputBlock.PointerPressed += OnOutputPointerPressed;
        PointerPressed += (_, _) => Focus();
        SizeChanged += (_, _) => NotifyResize();
    }

    private void CacheThemeBrushes()
    {
        _defaultFg = Brush.Parse(_theme.Foreground);
        _currentFg = _defaultFg;

        _ansiNormal[0] = Brush.Parse(_theme.Black);
        _ansiNormal[1] = Brush.Parse(_theme.Red);
        _ansiNormal[2] = Brush.Parse(_theme.Green);
        _ansiNormal[3] = Brush.Parse(_theme.Yellow);
        _ansiNormal[4] = Brush.Parse(_theme.Blue);
        _ansiNormal[5] = Brush.Parse(_theme.Magenta);
        _ansiNormal[6] = Brush.Parse(_theme.Cyan);
        _ansiNormal[7] = Brush.Parse(_theme.White);

        _ansiBright[0] = Brush.Parse(_theme.BrightBlack);
        _ansiBright[1] = Brush.Parse(_theme.BrightRed);
        _ansiBright[2] = Brush.Parse(_theme.BrightGreen);
        _ansiBright[3] = Brush.Parse(_theme.BrightYellow);
        _ansiBright[4] = Brush.Parse(_theme.BrightBlue);
        _ansiBright[5] = Brush.Parse(_theme.BrightMagenta);
        _ansiBright[6] = Brush.Parse(_theme.BrightCyan);
        _ansiBright[7] = Brush.Parse(_theme.BrightWhite);
    }

    public void ApplyTheme(string? themeId, string? fontFamily, double fontSize)
    {
        _theme = TerminalThemes.Resolve(themeId);
        RootBorder.Background = Brush.Parse(_theme.Background);
        OutputBlock.Foreground = Brush.Parse(_theme.Foreground);
        OutputBlock.SelectionBrush = Brush.Parse(_theme.SelectionBackground);
        CacheThemeBrushes();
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
        lock (_pendingLock)
        {
            _pendingText.Clear();
        }
        Dispatcher.UIThread.Post(() =>
        {
            OutputBlock.Inlines?.Clear();
            ResetSgr();
        });
    }

    public void AppendText(string text)
    {
        if (string.IsNullOrEmpty(text)) return;

        bool schedule = false;
        lock (_pendingLock)
        {
            _pendingText.Append(text);
            if (!_flushScheduled)
            {
                _flushScheduled = true;
                schedule = true;
            }
        }

        if (schedule)
        {
            Dispatcher.UIThread.Post(FlushPendingOutput, DispatcherPriority.Background);
        }
    }

    private void FlushPendingOutput()
    {
        string raw;
        lock (_pendingLock)
        {
            _flushScheduled = false;
            if (_pendingText.Length == 0) return;
            raw = _pendingText.ToString();
            _pendingText.Clear();
        }

        var cleaned = raw.Contains('\x1B') || raw.Contains('\a')
            ? OscRegex.Replace(raw, string.Empty).Replace("\a", string.Empty)
            : raw;

        var inlines = OutputBlock.Inlines ??= new InlineCollection();
        int idx = 0;

        if (cleaned.Contains('\x1B'))
        {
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
                else if (cmd == "J" && paramStr == "2")
                {
                    inlines.Clear();
                }

                idx = m.Index + m.Length;
            }
        }

        if (idx < cleaned.Length)
        {
            AppendStyledSegment(inlines, idx == 0 ? cleaned : cleaned.Substring(idx));
        }

        if (inlines.Count > MaxRuns)
        {
            int removeCount = inlines.Count - TrimTargetRuns;
            inlines.RemoveRange(0, removeCount);
        }

        TerminalScroll.ScrollToEnd();
    }

    private void AppendStyledSegment(InlineCollection inlines, string segment)
    {
        if (string.IsNullOrEmpty(segment)) return;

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
                    _currentFg = _defaultFg;
                    break;
                case 49:
                    _currentBg = null;
                    break;
                case >= 30 and <= 37:
                    _currentFg = (_bold ? _ansiBright : _ansiNormal)[code - 30];
                    break;
                case >= 90 and <= 97:
                    _currentFg = _ansiBright[code - 90];
                    break;
                case >= 40 and <= 47:
                    _currentBg = _ansiNormal[code - 40];
                    break;
                case >= 100 and <= 107:
                    _currentBg = _ansiBright[code - 100];
                    break;
            }
        }
    }

    private void ResetSgr()
    {
        _currentFg = _defaultFg;
        _currentBg = null;
        _bold = false;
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

        if ((ctrl && e.Key == Key.V) || (ctrl && shift && e.Key == Key.V))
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
        if (cols == _lastCols && rows == _lastRows) return;
        _lastCols = cols;
        _lastRows = rows;
        TerminalResized?.Invoke(cols, rows);
    }
}
