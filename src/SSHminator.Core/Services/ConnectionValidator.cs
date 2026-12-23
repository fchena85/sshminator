using SSHminator.Core.Models;

namespace SSHminator.Core.Services;

public static class ConnectionValidator
{
    public static (bool IsValid, string? ErrorMessage) ValidateFolderName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return (false, "Ingresá un nombre para la carpeta.");

        if (name.Trim().Length > 80)
            return (false, "El nombre de la carpeta no puede superar los 80 caracteres.");

        return (true, null);
    }

    public static (bool IsValid, string? ErrorMessage) ValidateConnection(ConnectionEntry entry)
    {
        if (string.IsNullOrWhiteSpace(entry.Name))
            return (false, "Ingresá un nombre para identificar la conexión.");

        if (entry.Protocol == ConnectionProtocol.Cmd)
            return (true, null);

        if (string.IsNullOrWhiteSpace(entry.Host))
            return (false, "Ingresá una dirección IP o hostname.");

        if (entry.Port is < 1 or > 65535)
            return (false, "El puerto debe estar entre 1 y 65535.");

        return (true, null);
    }

    public static string GetFolderPathLabel(WorkspaceData workspace, string? folderId)
    {
        if (string.IsNullOrWhiteSpace(folderId))
            return "Raíz";

        var map = workspace.Folders.ToDictionary(f => f.Id);
        var parts = new Stack<string>();
        var visited = new HashSet<string>();
        var current = folderId;

        while (!string.IsNullOrWhiteSpace(current) && map.TryGetValue(current, out var folder) && visited.Add(current))
        {
            parts.Push(folder.Name);
            current = folder.ParentFolderId;
        }

        return parts.Count == 0 ? "Raíz" : string.Join(" / ", parts);
    }

    public static bool WouldCreateCycle(WorkspaceData workspace, string folderId, string? newParentFolderId)
    {
        if (string.IsNullOrWhiteSpace(newParentFolderId))
            return false;

        if (string.Equals(folderId, newParentFolderId, StringComparison.Ordinal))
            return true;

        var map = workspace.Folders.ToDictionary(f => f.Id);
        var visited = new HashSet<string>();
        var current = newParentFolderId;

        while (!string.IsNullOrWhiteSpace(current) && map.TryGetValue(current, out var folder) && visited.Add(current))
        {
            if (string.Equals(folder.Id, folderId, StringComparison.Ordinal))
                return true;
            current = folder.ParentFolderId;
        }

        return false;
    }

    public static HashSet<string> CollectFolderSubtreeIds(WorkspaceData workspace, string rootFolderId)
    {
        var result = new HashSet<string> { rootFolderId };
        bool added;
        do
        {
            added = false;
            foreach (var f in workspace.Folders)
            {
                if (f.ParentFolderId != null && result.Contains(f.ParentFolderId) && result.Add(f.Id))
                    added = true;
            }
        } while (added);

        return result;
    }

    public static (int DeletedFolders, int DeletedConnections) DeleteFolderRecursive(WorkspaceData workspace, string folderId)
    {
        var toDelete = CollectFolderSubtreeIds(workspace, folderId);
        var removedConnections = workspace.Connections.RemoveAll(c => c.FolderId != null && toDelete.Contains(c.FolderId));
        var removedFolders = workspace.Folders.RemoveAll(f => toDelete.Contains(f.Id));
        return (removedFolders, removedConnections);
    }

    public static IReadOnlyList<ConnectionEntry> SearchConnections(WorkspaceData workspace, string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return workspace.Connections.OrderBy(c => c.SortOrder).ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ToList();

        var q = query.Trim();
        return workspace.Connections
            .Where(c =>
                c.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                c.Host.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                c.Username.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                c.Protocol.ToString().Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (c.Notes?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false) ||
                GetFolderPathLabel(workspace, c.FolderId).Contains(q, StringComparison.OrdinalIgnoreCase))
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static int MergeWorkspace(WorkspaceData target, WorkspaceData incoming)
    {
        var existingFolderIds = target.Folders.Select(f => f.Id).ToHashSet();
        var existingConnIds = target.Connections.Select(c => c.Id).ToHashSet();
        int imported = 0;

        foreach (var folder in incoming.Folders)
        {
            if (existingFolderIds.Add(folder.Id))
                target.Folders.Add(folder);
        }

        foreach (var conn in incoming.Connections)
        {
            if (existingConnIds.Add(conn.Id))
            {
                target.Connections.Add(conn);
                imported++;
            }
        }

        return imported;
    }

    public static IReadOnlyList<ConnectionFolder> OrderFolders(
        IEnumerable<ConnectionFolder> folders,
        FolderSortDirection direction)
    {
        return direction == FolderSortDirection.NameDesc
            ? folders.OrderByDescending(f => f.Name, StringComparer.OrdinalIgnoreCase).ToList()
            : folders.OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static bool MoveFolder(WorkspaceData workspace, string folderId, string? targetParentFolderId)
    {
        var folder = workspace.Folders.FirstOrDefault(f => f.Id == folderId);
        if (folder == null) return false;

        if (string.Equals(folder.ParentFolderId, targetParentFolderId, StringComparison.Ordinal))
            return false;

        if (WouldCreateCycle(workspace, folderId, targetParentFolderId))
            return false;

        if (targetParentFolderId != null)
        {
            var target = workspace.Folders.FirstOrDefault(f => f.Id == targetParentFolderId);
            if (target == null) return false;
            target.IsExpanded = true;
        }

        folder.ParentFolderId = targetParentFolderId;
        return true;
    }

    public static bool MoveConnection(WorkspaceData workspace, string connectionId, string? targetFolderId)
    {
        var conn = workspace.Connections.FirstOrDefault(c => c.Id == connectionId);
        if (conn == null) return false;

        if (string.Equals(conn.FolderId, targetFolderId, StringComparison.Ordinal))
            return false;

        if (targetFolderId != null)
        {
            var target = workspace.Folders.FirstOrDefault(f => f.Id == targetFolderId);
            if (target == null) return false;
            target.IsExpanded = true;
        }

        conn.FolderId = targetFolderId;
        conn.UpdatedAt = DateTimeOffset.UtcNow;
        return true;
    }

    public static string? GetSshVersionWarning(SshProtocolVersion version) =>
        version == SshProtocolVersion.Ssh1
            ? "SSH-1 es un protocolo obsoleto e inseguro. SSH.NET y OpenSSH modernos solo negocian SSH-2; este perfil quedará guardado como referencia heredada y se intentará SSH-2 si el servidor lo admite."
            : null;
}
