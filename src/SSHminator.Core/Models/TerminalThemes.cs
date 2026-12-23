namespace SSHminator.Core.Models;

public sealed record TerminalThemePreset(
    string Id,
    string Name,
    bool IsLight,
    string Background,
    string Foreground,
    string Cursor,
    string CursorAccent,
    string SelectionBackground,
    string Black,
    string Red,
    string Green,
    string Yellow,
    string Blue,
    string Magenta,
    string Cyan,
    string White,
    string BrightBlack,
    string BrightRed,
    string BrightGreen,
    string BrightYellow,
    string BrightBlue,
    string BrightMagenta,
    string BrightCyan,
    string BrightWhite);

public static class TerminalThemes
{
    public static IReadOnlyList<string> FontPresets { get; } = new[]
    {
        "Cascadia Code, Consolas, Courier New, monospace",
        "Consolas, 'Courier New', monospace",
        "'JetBrains Mono', Consolas, monospace",
        "'Fira Code', Consolas, monospace",
        "'Lucida Console', Consolas, monospace",
        "'Courier New', monospace"
    };

    public static IReadOnlyList<TerminalThemePreset> Presets { get; } = new[]
    {
        new TerminalThemePreset(
            Id: "midnight-slate",
            Name: "Midnight Slate (Oscuro)",
            IsLight: false,
            Background: "#0A0F1A",
            Foreground: "#E2E8F0",
            Cursor: "#38BDF8",
            CursorAccent: "#0A0F1A",
            SelectionBackground: "rgba(56, 189, 248, 0.28)",
            Black: "#1E293B", Red: "#F87171", Green: "#34D399", Yellow: "#FBBF24",
            Blue: "#60A5FA", Magenta: "#C084FC", Cyan: "#22D3EE", White: "#CBD5E1",
            BrightBlack: "#475569", BrightRed: "#FCA5A5", BrightGreen: "#6EE7B7", BrightYellow: "#FDE68A",
            BrightBlue: "#93C5FD", BrightMagenta: "#D8B4FE", BrightCyan: "#67E8F9", BrightWhite: "#F8FAFC"),

        new TerminalThemePreset(
            Id: "git-dark",
            Name: "Git Dark (GitHub Dark)",
            IsLight: false,
            Background: "#0D1117",
            Foreground: "#C9D1D9",
            Cursor: "#58A6FF",
            CursorAccent: "#0D1117",
            SelectionBackground: "rgba(56, 139, 253, 0.30)",
            Black: "#484F58", Red: "#FF7B72", Green: "#3FB950", Yellow: "#D29922",
            Blue: "#58A6FF", Magenta: "#BC8CFF", Cyan: "#39C5CF", White: "#B1BAC4",
            BrightBlack: "#6E7681", BrightRed: "#FFA198", BrightGreen: "#56D364", BrightYellow: "#E3B341",
            BrightBlue: "#79C0FF", BrightMagenta: "#D2A8FF", BrightCyan: "#56D4DD", BrightWhite: "#F0F6FC"),

        new TerminalThemePreset(
            Id: "git-light",
            Name: "Git Light (GitHub Light)",
            IsLight: true,
            Background: "#FFFFFF",
            Foreground: "#24292F",
            Cursor: "#0969DA",
            CursorAccent: "#FFFFFF",
            SelectionBackground: "rgba(9, 105, 218, 0.20)",
            Black: "#24292F", Red: "#CF222E", Green: "#116329", Yellow: "#4D2D00",
            Blue: "#0969DA", Magenta: "#8250DF", Cyan: "#1B7C83", White: "#6E7781",
            BrightBlack: "#57606A", BrightRed: "#A40E26", BrightGreen: "#1A7F37", BrightYellow: "#633C01",
            BrightBlue: "#218BFF", BrightMagenta: "#A475F9", BrightCyan: "#3192AA", BrightWhite: "#8C959F"),

        new TerminalThemePreset(
            Id: "tango",
            Name: "Tango (Linux / Guake)",
            IsLight: false,
            Background: "#2E3436",
            Foreground: "#EEEEEC",
            Cursor: "#FCE94F",
            CursorAccent: "#2E3436",
            SelectionBackground: "rgba(114, 159, 207, 0.35)",
            Black: "#2E3436", Red: "#CC0000", Green: "#4E9A06", Yellow: "#C4A000",
            Blue: "#3465A4", Magenta: "#75507B", Cyan: "#06989A", White: "#D3D7CF",
            BrightBlack: "#555753", BrightRed: "#EF2929", BrightGreen: "#8AE234", BrightYellow: "#FCE94F",
            BrightBlue: "#729FCF", BrightMagenta: "#AD7FA8", BrightCyan: "#34E2E2", BrightWhite: "#EEEEEC"),

        new TerminalThemePreset(
            Id: "dracula",
            Name: "Dracula",
            IsLight: false,
            Background: "#282A36",
            Foreground: "#F8F8F2",
            Cursor: "#FF79C6",
            CursorAccent: "#282A36",
            SelectionBackground: "rgba(68, 71, 90, 0.70)",
            Black: "#21222C", Red: "#FF5555", Green: "#50FA7B", Yellow: "#F1FA8C",
            Blue: "#BD93F9", Magenta: "#FF79C6", Cyan: "#8BE9FD", White: "#F8F8F2",
            BrightBlack: "#6272A4", BrightRed: "#FF6E6E", BrightGreen: "#69FF94", BrightYellow: "#FFFFA5",
            BrightBlue: "#D6ACFF", BrightMagenta: "#FF92DF", BrightCyan: "#A4FFFF", BrightWhite: "#FFFFFF"),

        new TerminalThemePreset(
            Id: "one-dark",
            Name: "One Dark",
            IsLight: false,
            Background: "#282C34",
            Foreground: "#ABB2BF",
            Cursor: "#528BFF",
            CursorAccent: "#282C34",
            SelectionBackground: "rgba(62, 68, 81, 0.70)",
            Black: "#282C34", Red: "#E06C75", Green: "#98C379", Yellow: "#E5C07B",
            Blue: "#61AFEF", Magenta: "#C678DD", Cyan: "#56B6C2", White: "#ABB2BF",
            BrightBlack: "#5C6370", BrightRed: "#E06C75", BrightGreen: "#98C379", BrightYellow: "#E5C07B",
            BrightBlue: "#61AFEF", BrightMagenta: "#C678DD", BrightCyan: "#56B6C2", BrightWhite: "#FFFFFF"),

        new TerminalThemePreset(
            Id: "monokai",
            Name: "Monokai",
            IsLight: false,
            Background: "#272822",
            Foreground: "#F8F8F2",
            Cursor: "#F92672",
            CursorAccent: "#272822",
            SelectionBackground: "rgba(73, 72, 62, 0.75)",
            Black: "#272822", Red: "#F92672", Green: "#A6E22E", Yellow: "#F4BF75",
            Blue: "#66D9EF", Magenta: "#AE81FF", Cyan: "#A1EFE4", White: "#F8F8F2",
            BrightBlack: "#75715E", BrightRed: "#F92672", BrightGreen: "#A6E22E", BrightYellow: "#F4BF75",
            BrightBlue: "#66D9EF", BrightMagenta: "#AE81FF", BrightCyan: "#A1EFE4", BrightWhite: "#F9F8F5"),

        new TerminalThemePreset(
            Id: "solarized-dark",
            Name: "Solarized Dark",
            IsLight: false,
            Background: "#002B36",
            Foreground: "#839496",
            Cursor: "#93A1A1",
            CursorAccent: "#002B36",
            SelectionBackground: "rgba(7, 54, 66, 0.85)",
            Black: "#073642", Red: "#DC322F", Green: "#859900", Yellow: "#B58900",
            Blue: "#268BD2", Magenta: "#D33682", Cyan: "#2AA198", White: "#EEE8D5",
            BrightBlack: "#586E75", BrightRed: "#CB4B16", BrightGreen: "#586E75", BrightYellow: "#657B83",
            BrightBlue: "#839496", BrightMagenta: "#6C71C4", BrightCyan: "#93A1A1", BrightWhite: "#FDF6E3"),

        new TerminalThemePreset(
            Id: "nord",
            Name: "Nord",
            IsLight: false,
            Background: "#2E3440",
            Foreground: "#D8DEE9",
            Cursor: "#88C0D0",
            CursorAccent: "#2E3440",
            SelectionBackground: "rgba(76, 86, 106, 0.55)",
            Black: "#3B4252", Red: "#BF616A", Green: "#A3BE8C", Yellow: "#EBCB8B",
            Blue: "#81A1C1", Magenta: "#B48EAD", Cyan: "#88C0D0", White: "#E5E9F0",
            BrightBlack: "#4C566A", BrightRed: "#BF616A", BrightGreen: "#A3BE8C", BrightYellow: "#EBCB8B",
            BrightBlue: "#81A1C1", BrightMagenta: "#B48EAD", BrightCyan: "#8FBCBB", BrightWhite: "#ECEFF4")
    };

    public static TerminalThemePreset Resolve(string? id)
    {
        if (!string.IsNullOrWhiteSpace(id))
        {
            var found = Presets.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));
            if (found != null) return found;
        }
        return Presets[0];
    }
}
