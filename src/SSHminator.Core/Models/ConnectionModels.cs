using System.Text.Json.Serialization;

namespace SSHminator.Core.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ConnectionProtocol
{
    Ssh,
    Rdp,
    Cmd
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum SshProtocolVersion
{
    Ssh2,
    Ssh1
}

public sealed class ConnectionFolder
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Nueva carpeta";
    public string? ParentFolderId { get; set; }
    public string AccentColor { get; set; } = "#38BDF8";
    public bool IsExpanded { get; set; } = true;
    public int SortOrder { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class ConnectionEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public string? FolderId { get; set; }
    public ConnectionProtocol Protocol { get; set; } = ConnectionProtocol.Ssh;
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 22;
    public string Username { get; set; } = string.Empty;
    public string? Domain { get; set; }

    /// <summary>
    /// Encrypted password stored using the configured ISecretProtector (prefix indicates scheme).
    /// </summary>
    public string? ProtectedPassword { get; set; }

    public SshProtocolVersion SshVersion { get; set; } = SshProtocolVersion.Ssh2;
    public string AccentColor { get; set; } = "#34D399";
    public string? Notes { get; set; }

    // CMD local shell settings
    public string? CmdWorkingDirectory { get; set; }
    public string? CmdStartupCommands { get; set; }

    // RDP convenience settings
    public bool RdpSmartSizing { get; set; } = true;
    public bool RdpRedirectClipboard { get; set; } = true;
    public bool RdpIgnoreCertWarnings { get; set; } = true;

    public int SortOrder { get; set; }
    public int ConnectCount { get; set; }
    public DateTimeOffset? LastConnectedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public static int GetDefaultPort(ConnectionProtocol protocol) => protocol switch
    {
        ConnectionProtocol.Ssh => 22,
        ConnectionProtocol.Rdp => 3389,
        _ => 0
    };
}

public sealed class WorkspaceData
{
    public int SchemaVersion { get; set; } = 1;
    public List<ConnectionFolder> Folders { get; set; } = new();
    public List<ConnectionEntry> Connections { get; set; } = new();
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum FolderSortDirection
{
    NameAsc,
    NameDesc
}

public sealed class AppSettings
{
    // Guake drop-down behavior
    public string Hotkey { get; set; } = "F12";
    public bool HideOnBlur { get; set; } = true;
    public bool PinWindow { get; set; } = false;
    public bool StartMinimizedToTray { get; set; } = false;
    public double WindowHeightPercent { get; set; } = 0.65;
    public double WindowWidthPercent { get; set; } = 0.92;
    public double WindowOpacity { get; set; } = 0.97;
    public int AnimationDurationMs { get; set; } = 180;
    public double SidebarWidth { get; set; } = 280;
    public bool SidebarCollapsed { get; set; } = false;
    public FolderSortDirection FolderSortDirection { get; set; } = FolderSortDirection.NameAsc;

    // Terminal / RDP defaults
    public string TerminalThemeId { get; set; } = "midnight-slate";
    public int TerminalFontSize { get; set; } = 14;
    public string TerminalFontFamily { get; set; } = "Cascadia Code, Consolas, Courier New, monospace";
    public int TerminalScrollback { get; set; } = 5000;
    public bool ConfirmBeforeClosingActiveTabs { get; set; } = true;
    public bool EnableSshSyntaxHighlight { get; set; } = true;

    // Security / portable mode
    public bool ProtectPasswordsWithDpapi { get; set; } = true;
}
