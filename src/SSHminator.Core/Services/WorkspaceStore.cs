using System.Text.Json;
using SSHminator.Core.Models;

namespace SSHminator.Core.Services;

public sealed class WorkspaceStore
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly string _dataDirectory;
    private readonly object _lock = new();

    public string DataDirectory => _dataDirectory;
    public string ConnectionsFilePath => Path.Combine(_dataDirectory, "connections.json");
    public string SettingsFilePath => Path.Combine(_dataDirectory, "settings.json");

    public WorkspaceStore(string dataDirectory)
    {
        _dataDirectory = dataDirectory;
        Directory.CreateDirectory(_dataDirectory);
    }

    public WorkspaceData LoadWorkspace()
    {
        lock (_lock)
        {
            if (!File.Exists(ConnectionsFilePath))
            {
                var empty = new WorkspaceData();
                SaveWorkspaceUnlocked(empty);
                return empty;
            }

            try
            {
                var json = File.ReadAllText(ConnectionsFilePath);
                var data = JsonSerializer.Deserialize<WorkspaceData>(json, JsonOptions);
                return data ?? new WorkspaceData();
            }
            catch
            {
                // Keep corrupt copy for safety and start cleanly
                var backup = ConnectionsFilePath + $".bak-{DateTime.UtcNow:yyyyMMddHHmmss}";
                try { File.Copy(ConnectionsFilePath, backup, overwrite: true); } catch { }
                return new WorkspaceData();
            }
        }
    }

    public void SaveWorkspace(WorkspaceData data)
    {
        lock (_lock)
        {
            SaveWorkspaceUnlocked(data);
        }
    }

    public AppSettings LoadSettings()
    {
        lock (_lock)
        {
            if (!File.Exists(SettingsFilePath))
            {
                var defaults = new AppSettings();
                SaveSettingsUnlocked(defaults);
                return defaults;
            }

            try
            {
                var json = File.ReadAllText(SettingsFilePath);
                var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
                NormalizeSettings(settings);
                return settings;
            }
            catch
            {
                return new AppSettings();
            }
        }
    }

    public void SaveSettings(AppSettings settings)
    {
        lock (_lock)
        {
            NormalizeSettings(settings);
            SaveSettingsUnlocked(settings);
        }
    }

    public void ExportWorkspace(WorkspaceData data, string destinationPath)
    {
        var json = JsonSerializer.Serialize(data, JsonOptions);
        WriteFileAtomic(destinationPath, json);
    }

    public WorkspaceData ImportWorkspace(string sourcePath)
    {
        var json = File.ReadAllText(sourcePath);
        return JsonSerializer.Deserialize<WorkspaceData>(json, JsonOptions)
               ?? throw new InvalidDataException("El archivo JSON no contiene un workspace válido de SSHminator.");
    }

    private void SaveWorkspaceUnlocked(WorkspaceData data)
    {
        var json = JsonSerializer.Serialize(data, JsonOptions);
        WriteFileAtomic(ConnectionsFilePath, json);
    }

    private void SaveSettingsUnlocked(AppSettings settings)
    {
        var json = JsonSerializer.Serialize(settings, JsonOptions);
        WriteFileAtomic(SettingsFilePath, json);
    }

    private static void NormalizeSettings(AppSettings s)
    {
        s.WindowHeightPercent = Math.Clamp(s.WindowHeightPercent, 0.30, 1.00);
        s.WindowWidthPercent = Math.Clamp(s.WindowWidthPercent, 0.45, 1.00);
        s.WindowOpacity = Math.Clamp(s.WindowOpacity, 0.55, 1.00);
        s.AnimationDurationMs = Math.Clamp(s.AnimationDurationMs, 0, 500);
        s.SidebarWidth = Math.Clamp(s.SidebarWidth, 210, 480);
        s.TerminalFontSize = Math.Clamp(s.TerminalFontSize, 9, 28);
        s.TerminalScrollback = Math.Clamp(s.TerminalScrollback, 500, 50000);
        if (string.IsNullOrWhiteSpace(s.Hotkey))
            s.Hotkey = "F12";
    }

    private static void WriteFileAtomic(string path, string content)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var tempPath = path + ".tmp";
        File.WriteAllText(tempPath, content);
        File.Move(tempPath, path, overwrite: true);
    }
}
