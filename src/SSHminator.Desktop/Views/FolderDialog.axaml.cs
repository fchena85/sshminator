using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
using SSHminator.Core.Models;
using SSHminator.Core.Services;

namespace SSHminator.Desktop.Views;

public partial class FolderDialog : Window
{
    public sealed class FolderChoice
    {
        public string? Id { get; init; }
        public string Label { get; init; } = string.Empty;
        public override string ToString() => Label;
    }

    private readonly WorkspaceData _workspace;
    private readonly ConnectionFolder? _existing;

    public FolderDialog() : this(new WorkspaceData(), null, null) { }

    public FolderDialog(WorkspaceData workspace, ConnectionFolder? existing, string? defaultParentId)
    {
        InitializeComponent();
        _workspace = workspace;
        _existing = existing;

        TxtTitle.Text = existing is null ? "Nueva carpeta" : "Editar carpeta";
        TxtName.Text = existing?.Name ?? string.Empty;

        var choices = new List<FolderChoice>
        {
            new() { Id = null, Label = "(Raíz)" }
        };

        foreach (var folder in _workspace.Folders.OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
        {
            if (existing is not null && (folder.Id == existing.Id || ConnectionValidator.WouldCreateCycle(_workspace, existing.Id, folder.Id)))
                continue;

            choices.Add(new FolderChoice
            {
                Id = folder.Id,
                Label = ConnectionValidator.GetFolderPathLabel(_workspace, folder.Id)
            });
        }

        CmbParent.ItemsSource = choices;
        var targetParent = existing?.ParentFolderId ?? defaultParentId;
        CmbParent.SelectedItem = choices.FirstOrDefault(c => c.Id == targetParent) ?? choices[0];

        BtnCancel.Click += (_, _) => Close(null);
        BtnSave.Click += (_, _) => OnSave();
    }

    private void OnSave()
    {
        var name = TxtName.Text?.Trim() ?? string.Empty;
        var (isValid, err) = ConnectionValidator.ValidateFolderName(name);
        if (!isValid)
        {
            TxtError.Text = err;
            TxtError.IsVisible = true;
            return;
        }

        var parentId = (CmbParent.SelectedItem as FolderChoice)?.Id;
        var folder = _existing is null
            ? new ConnectionFolder { Name = name, ParentFolderId = parentId }
            : new ConnectionFolder { Id = _existing.Id, Name = name, ParentFolderId = parentId, IsExpanded = _existing.IsExpanded };

        Close(folder);
    }
}
