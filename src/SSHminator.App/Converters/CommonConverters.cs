using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using SSHminator.Core.Models;

namespace SSHminator.App.Converters;

public sealed class HexToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is string hex && !string.IsNullOrWhiteSpace(hex))
        {
            try
            {
                var color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex);
                var brush = new SolidColorBrush(color);
                brush.Freeze();
                return brush;
            }
            catch { }
        }
        return System.Windows.Media.Brushes.DeepSkyBlue;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class BoolToVisibilityConverter : IValueConverter
{
    public bool Invert { get; set; }

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var flag = value is bool b && b;
        if (Invert) flag = !flag;
        return flag ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => value is Visibility v && v == Visibility.Visible;
}

public sealed class ProtocolBadgeTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        ConnectionProtocol.Rdp => "RDP",
        ConnectionProtocol.Cmd => "CMD",
        _ => "SSH"
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class ProtocolBadgeBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush SshBrush = CreateFrozen(16, 185, 129);  // Emerald
    private static readonly SolidColorBrush RdpBrush = CreateFrozen(56, 189, 248);  // Sky Cyan
    private static readonly SolidColorBrush CmdBrush = CreateFrozen(251, 191, 36);  // Amber

    private static SolidColorBrush CreateFrozen(byte r, byte g, byte b)
    {
        var br = new SolidColorBrush(System.Windows.Media.Color.FromRgb(r, g, b));
        br.Freeze();
        return br;
    }

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        ConnectionProtocol.Rdp => RdpBrush,
        ConnectionProtocol.Cmd => CmdBrush,
        _ => SshBrush
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class ProtocolBadgeBgConverter : IValueConverter
{
    private static readonly SolidColorBrush SshBg = CreateFrozen(38, 16, 185, 129);
    private static readonly SolidColorBrush RdpBg = CreateFrozen(38, 56, 189, 248);
    private static readonly SolidColorBrush CmdBg = CreateFrozen(38, 245, 158, 11);

    private static SolidColorBrush CreateFrozen(byte a, byte r, byte g, byte b)
    {
        var br = new SolidColorBrush(System.Windows.Media.Color.FromArgb(a, r, g, b));
        br.Freeze();
        return br;
    }

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        ConnectionProtocol.Rdp => RdpBg,
        ConnectionProtocol.Cmd => CmdBg,
        _ => SshBg
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
