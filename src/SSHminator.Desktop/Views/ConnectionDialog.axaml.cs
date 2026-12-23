using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
using SSHminator.Core.Models;
using SSHminator.Core.Security;
using SSHminator.Core.Services;

namespace SSHminator.Desktop.Views;

public partial class ConnectionDialog : Window
{
    public sealed class FolderChoice
    {
        public string? Id { get; init; }
        public string Label { get; init; } = string.Empty;
        public override string ToString() => Label;
    }

    private readonly WorkspaceData _workspace;
    private readonly ISecretProtector _protector;
    private readonly ConnectionEntry? _existing;
    private bool _portEditedManually;

    public ConnectionDialog() : this(new WorkspaceData(), new PlainPortableSecretProtector(), null, null) { }

    public ConnectionDialog(WorkspaceData workspace, ISecretProtector protector, ConnectionEntry? existing, string? defaultFolderId)
    {
        InitializeComponent();
        _workspace = workspace;
        _protector = protector;
        _existing = existing;

        TxtTitle.Text = existing is null ? "Nueva conexión" : "Editar conexión";

        var folders = new List<FolderChoice> { new() { Id = null, Label = "(Raíz)" } };
        foreach (var f in _workspace.Folders.OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
        {
            folders.Add(new FolderChoice { Id = f.Id, Label = ConnectionValidator.GetFolderPathLabel(_workspace, f.Id) });
        }
        CmbFolder.ItemsSource = folders;
        var targetFolder = existing?.FolderId ?? defaultFolderId;
        CmbFolder.SelectedItem = folders.FirstOrDefault(f => f.Id == targetFolder) ?? folders[0];

        CmbProtocol.ItemsSource = new[] { "SSH", "RDP", "Shell Local" };
        CmbSshVersion.ItemsSource = new[] { "SSH-2 (Recomendado)", "SSH-1 (Legacy)" };

        if (existing is not null)
        {
            TxtName.Text = existing.Name;
            TxtHost.Text = existing.Host;
            TxtPort.Text = existing.Port.ToString();
            TxtUsername.Text = existing.Username;
            TxtPassword.Text = _protector.TryUnprotect(existing.ProtectedPassword, out var plain, out _) ? plain : string.Empty;
            TxtDomain.Text = existing.Domain;
            TxtCmdCommands.Text = existing.CmdStartupCommands;
            TxtNotes.Text = existing.Notes;

            CmbProtocol.SelectedIndex = existing.Protocol switch
            {
                ConnectionProtocol.Ssh => 0,
                ConnectionProtocol.Rdp => 1,
                ConnectionProtocol.Cmd => 2,
                _ => 0
            };
            CmbSshVersion.SelectedIndex = existing.SshVersion == SshProtocolVersion.Ssh1 ? 1 : 0;
            _portEditedManually = true;
        }
        else
        {
            CmbProtocol.SelectedIndex = 0;
            CmbSshVersion.SelectedIndex = 0;
            TxtPort.Text = "22";
        }

        CmbProtocol.SelectionChanged += (_, _) => UpdateProtocolVisibility();
        CmbSshVersion.SelectionChanged += (_, _) => UpdateSshWarning();
        TxtPort.TextChanged += (_, _) =>
        {
            if (TxtPort.IsFocused) _portEditedManually = true;
        };

        UpdateProtocolVisibility();
        UpdateSshWarning();

        BtnCancel.Click += (_, _) => Close(null);
        BtnSave.Click += (_, _) => OnSave();
    }

    private ConnectionProtocol SelectedProtocol => CmbProtocol.SelectedIndex switch
    {
        1 => ConnectionProtocol.Rdp,
        2 => ConnectionProtocol.Cmd,
        _ => ConnectionProtocol.Ssh
    };

    private void UpdateProtocolVisibility()
    {
        var proto = SelectedProtocol;
        NetworkSection.IsVisible = proto != ConnectionProtocol.Cmd;
        SshSection.IsVisible = proto == ConnectionProtocol.Ssh;
        RdpSection.IsVisible = proto == ConnectionProtocol.Rdp;
        CmdSection.IsVisible = proto == ConnectionProtocol.Cmd;

        if (!_portEditedManually)
        {
            TxtPort.Text = proto == ConnectionProtocol.Rdp ? "3389" : "22";
        }
    }

    private void UpdateSshWarning()
    {
        var ver = CmbSshVersion.SelectedIndex == 1 ? SshProtocolVersion.Ssh1 : SshProtocolVersion.Ssh2;
        var warning = ConnectionValidator.GetSshVersionWarning(ver);
        TxtSshWarning.Text = warning ?? string.Empty;
        TxtSshWarning.IsVisible = !string.IsNullOrWhiteSpace(warning);
    }

    private void OnSave()
    {
        var proto = SelectedProtocol;
        int.TryParse(TxtPort.Text?.Trim(), out var port);

        var entry = new ConnectionEntry
        {
            Id = _existing?.Id ?? Guid.NewGuid().ToString("N"),
            FolderId = (CmbFolder.SelectedItem as FolderChoice)?.Id,
            Name = TxtName.Text?.Trim() ?? string.Empty,
            Protocol = proto,
            Host = TxtHost.Text?.Trim() ?? string.Empty,
            Port = port,
            Username = TxtUsername.Text?.Trim() ?? string.Empty,
            ProtectedPassword = string.IsNullOrEmpty(TxtPassword.Text) ? string.Empty : _protector.Protect(TxtPassword.Text),
            SshVersion = CmbSshVersion.SelectedIndex == 1 ? SshProtocolVersion.Ssh1 : SshProtocolVersion.Ssh2,
            Domain = TxtDomain.Text?.Trim() ?? string.Empty,
            CmdStartupCommands = TxtCmdCommands.Text ?? string.Empty,
            Notes = TxtNotes.Text?.Trim() ?? string.Empty,
            CreatedAt = _existing?.CreatedAt ?? DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };

        var (isValid, err) = ConnectionValidator.ValidateConnection(entry);
        if (!isValid)
        {
            TxtError.Text = err;
            TxtError.IsVisible = true;
            return;
        }

        Close(entry);
    }
}
