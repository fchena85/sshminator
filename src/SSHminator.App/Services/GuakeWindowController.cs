using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using SSHminator.App.Interop;
using SSHminator.Core.Models;

namespace SSHminator.App.Services;

public sealed class GuakeWindowController
{
    private readonly Window _window;
    private readonly Func<AppSettings> _getSettings;
    private bool _isAnimating;
    private bool _isVisible;
    private bool _suppressBlurHide;

    public bool IsShown => _isVisible && _window.IsVisible;
    public event Action<bool>? VisibilityStateChanged;

    public GuakeWindowController(Window window, Func<AppSettings> getSettings)
    {
        _window = window;
        _getSettings = getSettings;
    }

    public void SetSuppressBlurHide(bool suppress) => _suppressBlurHide = suppress;

    public void Toggle()
    {
        if (IsShown)
            SlideUpAndHide();
        else
            SlideDownAndShow();
    }

    public void SlideDownAndShow()
    {
        if (_isAnimating && _isVisible) return;

        var settings = _getSettings();
        var hwnd = new WindowInteropHelper(_window).EnsureHandle();
        NativeMethods.ApplyDarkWindowChrome(hwnd);

        var work = NativeMethods.GetActiveMonitorWorkArea();
        var scale = NativeMethods.GetWindowDpiScale(hwnd);

        var workW = work.Width / scale;
        var workH = work.Height / scale;
        var workL = work.Left / scale;
        var workT = work.Top / scale;

        var targetW = Math.Max(760, Math.Min(workW, workW * settings.WindowWidthPercent));
        var targetH = Math.Max(360, Math.Min(workH, workH * settings.WindowHeightPercent));
        var targetL = workL + (workW - targetW) / 2.0;

        _window.BeginAnimation(Window.TopProperty, null);
        _window.Width = targetW;
        _window.Height = targetH;
        _window.Left = targetL;
        _window.Opacity = settings.WindowOpacity;
        _window.Topmost = true;

        var startTop = workT - targetH;
        var durationMs = settings.AnimationDurationMs;

        _isVisible = true;
        VisibilityStateChanged?.Invoke(true);

        if (!_window.IsVisible)
            _window.Show();

        if (_window.WindowState == WindowState.Minimized)
            _window.WindowState = WindowState.Normal;

        if (durationMs <= 0)
        {
            _window.Top = workT;
            _window.Activate();
            NativeMethods.SetForegroundWindow(hwnd);
            _window.Focus();
            return;
        }

        _isAnimating = true;
        _window.Top = startTop;

        var anim = new DoubleAnimation(startTop, workT, TimeSpan.FromMilliseconds(durationMs))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        anim.Completed += (_, _) =>
        {
            _isAnimating = false;
            _window.Top = workT;
            _window.Activate();
            NativeMethods.SetForegroundWindow(hwnd);
        };

        _window.Activate();
        NativeMethods.SetForegroundWindow(hwnd);
        _window.BeginAnimation(Window.TopProperty, anim);
    }

    public void SlideUpAndHide()
    {
        if (!_window.IsVisible || (_isAnimating && !_isVisible)) return;

        var settings = _getSettings();
        var hwnd = new WindowInteropHelper(_window).EnsureHandle();
        var work = NativeMethods.GetActiveMonitorWorkArea();
        var scale = NativeMethods.GetWindowDpiScale(hwnd);
        var workT = work.Top / scale;
        var currentTop = _window.Top;
        var targetTop = workT - _window.Height - 8;
        var durationMs = Math.Max(0, (int)(settings.AnimationDurationMs * 0.85));

        _isVisible = false;
        VisibilityStateChanged?.Invoke(false);
        _window.BeginAnimation(Window.TopProperty, null);

        if (durationMs <= 0)
        {
            _window.Hide();
            return;
        }

        _isAnimating = true;
        var anim = new DoubleAnimation(currentTop, targetTop, TimeSpan.FromMilliseconds(durationMs))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        };
        anim.Completed += (_, _) =>
        {
            _isAnimating = false;
            if (!_isVisible)
                _window.Hide();
        };
        _window.BeginAnimation(Window.TopProperty, anim);
    }

    public void ApplyLiveGeometry()
    {
        if (!IsShown) return;
        var settings = _getSettings();
        var hwnd = new WindowInteropHelper(_window).EnsureHandle();
        var work = NativeMethods.GetActiveMonitorWorkArea();
        var scale = NativeMethods.GetWindowDpiScale(hwnd);

        var workW = work.Width / scale;
        var workH = work.Height / scale;
        var workL = work.Left / scale;
        var workT = work.Top / scale;

        var targetW = Math.Max(760, Math.Min(workW, workW * settings.WindowWidthPercent));
        var targetH = Math.Max(360, Math.Min(workH, workH * settings.WindowHeightPercent));

        _window.BeginAnimation(Window.TopProperty, null);
        _window.Width = targetW;
        _window.Height = targetH;
        _window.Left = workL + (workW - targetW) / 2.0;
        _window.Top = workT;
        _window.Opacity = settings.WindowOpacity;
    }

    public void HandleDeactivated()
    {
        var settings = _getSettings();
        if (_suppressBlurHide || settings.PinWindow || !settings.HideOnBlur || !IsShown)
            return;

        // Avoid hiding if a modal owned by this window is active
        if (_window.OwnedWindows.Count > 0)
            return;

        SlideUpAndHide();
    }
}
