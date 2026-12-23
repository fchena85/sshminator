using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using SSHminator.App.Interop;

namespace SSHminator.App.Services;

public sealed class GlobalHotkeyService : IDisposable
{
    private const int HotkeyId = 0x5348; // "SH"
    private HwndSource? _source;
    private IntPtr _hwnd;
    private bool _registered;

    public string CurrentHotkey { get; private set; } = "F12";
    public event Action? HotkeyPressed;

    public void Attach(Window window)
    {
        var helper = new WindowInteropHelper(window);
        _hwnd = helper.EnsureHandle();
        _source = HwndSource.FromHwnd(_hwnd);
        _source?.AddHook(WndProc);
    }

    public bool TryRegister(string hotkeyExpression, out string? errorMessage)
    {
        errorMessage = null;
        Unregister();

        if (!TryParseHotkey(hotkeyExpression, out var modifiers, out var virtualKey, out var normalized))
        {
            errorMessage = $"Atajo inválido: \"{hotkeyExpression}\". Usá por ejemplo F12, Ctrl+~, Alt+Space o Ctrl+Shift+T.";
            return false;
        }

        if (_hwnd == IntPtr.Zero)
        {
            errorMessage = "La ventana todavía no está inicializada.";
            return false;
        }

        var ok = NativeMethods.RegisterHotKey(_hwnd, HotkeyId, modifiers | NativeMethods.MOD_NOREPEAT, virtualKey);
        if (!ok)
        {
            errorMessage = $"No se pudo registrar el atajo \"{normalized}\". Es posible que otra aplicación lo esté usando.";
            return false;
        }

        _registered = true;
        CurrentHotkey = normalized;
        return true;
    }

    public void Unregister()
    {
        if (_registered && _hwnd != IntPtr.Zero)
        {
            NativeMethods.UnregisterHotKey(_hwnd, HotkeyId);
            _registered = false;
        }
    }

    public static bool TryParseHotkey(string? expression, out uint modifiers, out uint virtualKey, out string normalized)
    {
        modifiers = 0;
        virtualKey = 0;
        normalized = string.Empty;

        if (string.IsNullOrWhiteSpace(expression))
            return false;

        var parts = expression.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
            return false;

        var labels = new List<string>();
        Key? mainKey = null;

        foreach (var raw in parts)
        {
            var p = raw.ToUpperInvariant();
            switch (p)
            {
                case "CTRL":
                case "CONTROL":
                    modifiers |= NativeMethods.MOD_CONTROL;
                    if (!labels.Contains("Ctrl")) labels.Add("Ctrl");
                    break;
                case "ALT":
                    modifiers |= NativeMethods.MOD_ALT;
                    if (!labels.Contains("Alt")) labels.Add("Alt");
                    break;
                case "SHIFT":
                    modifiers |= NativeMethods.MOD_SHIFT;
                    if (!labels.Contains("Shift")) labels.Add("Shift");
                    break;
                case "WIN":
                case "META":
                    modifiers |= NativeMethods.MOD_WIN;
                    if (!labels.Contains("Win")) labels.Add("Win");
                    break;
                case "~":
                case "`":
                case "GRAVE":
                case "OEMTILDE":
                    mainKey = Key.OemTilde;
                    break;
                case "SPACE":
                case "ESPACIO":
                    mainKey = Key.Space;
                    break;
                default:
                    if (Enum.TryParse<Key>(raw, ignoreCase: true, out var parsed))
                        mainKey = parsed;
                    else
                        return false;
                    break;
            }
        }

        if (mainKey == null)
            return false;

        virtualKey = (uint)KeyInterop.VirtualKeyFromKey(mainKey.Value);
        if (virtualKey == 0)
            return false;

        var keyLabel = mainKey.Value == Key.OemTilde ? "~" : mainKey.Value.ToString();
        labels.Add(keyLabel);
        normalized = string.Join("+", labels);
        return true;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_HOTKEY && wParam.ToInt32() == HotkeyId)
        {
            handled = true;
            HotkeyPressed?.Invoke();
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        Unregister();
        if (_source != null)
        {
            _source.RemoveHook(WndProc);
            _source = null;
        }
    }
}
