using System.Text.RegularExpressions;

namespace SSHminator.Core.SSH;

/// <summary>
/// Adds ANSI SGR color sequences to plain-text terminal output (such as Cisco IOS, switches,
/// routers, and plain server logs) when the remote host does not emit ANSI colors itself.
/// Leaves output untouched if it already contains ANSI CSI escape sequences.
/// </summary>
public static partial class AnsiSyntaxHighlighter
{
    private const string Reset = "\x1b[0m";
    private const string Red = "\x1b[31m";
    private const string Green = "\x1b[32m";
    private const string Yellow = "\x1b[33m";
    private const string Cyan = "\x1b[36m";
    private const string BrightBlue = "\x1b[94m";
    private const string MagentaBold = "\x1b[1;35m";

    // Combined single-pass regex so inserted ANSI codes are never re-matched
    [GeneratedRegex(
        @"(?<prompt>^[A-Za-z0-9_.\-()]+(?:\([^)]+\))?[>#]\s*$)" +
        @"|(?<ip>\b(?:(?:25[0-5]|2[0-4]\d|[01]?\d\d?)\.){3}(?:25[0-5]|2[0-4]\d|[01]?\d\d?)(?:/\d{1,2})?\b)" +
        @"|(?<mac>\b[0-9a-fA-F]{4}\.[0-9a-fA-F]{4}\.[0-9a-fA-F]{4}\b|\b(?:[0-9a-fA-F]{2}:){5}[0-9a-fA-F]{2}\b)" +
        @"|(?<iface>\b(?:Gi|GigabitEthernet|Te|TenGigabitEthernet|Fa|FastEthernet|Tw|TwentyFiveGigE|Fo|FortyGigE|Hu|HundredGigE|Eth|Ethernet|Po|Port-channel|Vl|Vlan|Lo|Loopback|Ap|Tu|Tunnel)\d+(?:/\d+){0,3}(?:\.\d+)?\b)" +
        @"|(?<err>\b(?:err-disabled|administratively down|disabled|down|error|failed|fail|critical|offline|denied|unreachable|timeout)\b)" +
        @"|(?<ok>\b(?:connected|up|active|enabled|online|ok|success|established|listening|running|full|a-full)\b)" +
        @"|(?<warn>\b(?:notconnect|notconnected|standby|waiting|warning|warn|half|a-half|suspended|mismatch|trunk)\b)",
        RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.Compiled)]
    private static partial Regex TokenRegex();

    public static string HighlightIfPlain(string text)
    {
        if (string.IsNullOrEmpty(text))
            return text;

        // Do not interfere with interactive keystroke echo or partial tiny writes
        if (text.Length < 4 && !text.Contains('\n'))
            return text;

        // If the remote server already emits ANSI escape sequences (e.g. Linux ls/vim/htop), leave untouched
        if (text.Contains('\x1b'))
            return text;

        return TokenRegex().Replace(text, match =>
        {
            if (match.Groups["prompt"].Success)
                return $"{MagentaBold}{match.Value}{Reset}";
            if (match.Groups["ip"].Success || match.Groups["mac"].Success)
                return $"{BrightBlue}{match.Value}{Reset}";
            if (match.Groups["iface"].Success)
                return $"{Cyan}{match.Value}{Reset}";
            if (match.Groups["err"].Success)
                return $"{Red}{match.Value}{Reset}";
            if (match.Groups["ok"].Success)
                return $"{Green}{match.Value}{Reset}";
            if (match.Groups["warn"].Success)
                return $"{Yellow}{match.Value}{Reset}";
            return match.Value;
        });
    }
}
