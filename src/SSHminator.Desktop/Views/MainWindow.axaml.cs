using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using SSHminator.Core.Models;
using SSHminator.Core.Security;
using SSHminator.Core.Services;
using SSHminator.Desktop.Controls;
using SSHminator.Desktop.Services;

namespace SSHminator.Desktop.Views;

public partial class MainWindow : Window
{
    public sealed class ExplorerNode
    {
        public string Id { get; init; } = string.Empty;
        public bool IsFolder { get; init; }
        public ConnectionFolder? Folder { get; init; }
        public ConnectionEntry? Connection { get; init; }
        public string Icon { get; init; } = "📁";
        public string Label { get; init; } = string.Empty;
        public string Subtitle { get; init; } = string.Empty;
        public ObservableCollection<ExplorerNode> Children { get; } = new();
    }

    private const string DragDataFormat = "application/x-sshminator-node";

    private readonly string _dataDir;
    private readonly WorkspaceStore _store;
    private readonly ISecretProtector _protector = new PlainPortableSecretProtector();
    private WorkspaceData _workspace;
    private AppSettings _settings;

    private readonly ObservableCollection<SessionTabItem> _allTabs = new();
    private readonly ObservableCollection<SessionTabItem> _visibleTabs = new();
    private SessionTabItem? _activeTab;
    private Point _dragStartPoint;
    private ExplorerNode? _dragCandidate;

    public MainWindow()
    {
        InitializeComponent();

        _dataDir = PortablePaths.GetDataDirectory();
        _store = new WorkspaceStore(_dataDir);
        _workspace = _store.LoadWorkspace();
        _settings = _store.LoadSettings();

        TxtDataPath.Text = $"Datos: {_dataDir}";
        TabsBar.ItemsSource = _visibleTabs;

        UpdateSortButtonLabel();
        RefreshTree();

        TxtSearch.TextChanged += (_, _) => RefreshTree();
        BtnNewFolder.Click += async (_, _) => await CreateFolderAsync(GetSelectedFolderId());
        BtnNewConnection.Click += async (_, _) => await CreateConnectionAsync(GetSelectedFolderId());
        BtnSort.Click += (_, _) => ToggleSortDirection();
        BtnSettings.Click += async (_, _) => await OpenSettingsAsync();
        BtnExport.Click += async (_, _) => await ExportWorkspaceAsync();
        BtnImport.Click += async (_, _) => await ImportWorkspaceAsync();
        BtnToggleGuake.Click += (_, _) => HideToTrayMode();
        BtnHiddenTabs.Click += (_, _) => ShowHiddenTabsMenu();

        ConnectionsTree.DoubleTapped += async (_, _) =>
        {
            if (ConnectionsTree.SelectedItem is ExplorerNode { IsFolder: false, Connection: not null } node)
            {
                await OpenConnectionAsync(node.Connection);
            }
        };

        ConnectionsTree.AddHandler(PointerPressedEvent, OnTreePointerPressed, RoutingStrategies.Tunnel);
        ConnectionsTree.AddHandler(PointerMovedEvent, OnTreePointerMoved, RoutingStrategies.Tunnel);
        ConnectionsTree.AddHandler(DragDrop.DragOverEvent, OnTreeDragOver);
        ConnectionsTree.AddHandler(DragDrop.DropEvent, OnTreeDrop);
        SidebarDropRoot.AddHandler(DragDrop.DragOverEvent, OnTreeDragOver);
        SidebarDropRoot.AddHandler(DragDrop.DropEvent, OnRootDrop);

        MenuConnect.Click += async (_, _) =>
        {
            if (ConnectionsTree.SelectedItem is ExplorerNode { IsFolder: false, Connection: not null } node)
                await OpenConnectionAsync(node.Connection);
        };
        MenuAddFolder.Click += async (_, _) => await CreateFolderAsync(GetSelectedFolderId());
        MenuAddConnection.Click += async (_, _) => await CreateConnectionAsync(GetSelectedFolderId());
        MenuEdit.Click += async (_, _) => await EditSelectedNodeAsync();
        MenuDelete.Click += async (_, _) => await DeleteSelectedNodeAsync();

        TreeMenu.Opening += (_, _) =>
        {
            var node = ConnectionsTree.SelectedItem as ExplorerNode;
            MenuConnect.IsEnabled = node is { IsFolder: false };
            MenuEdit.IsEnabled = node is not null;
            MenuDelete.IsEnabled = node is not null;
        };

        Closing += (_, _) =>
        {
            foreach (var tab in _allTabs)
                tab.Dispose();
        };
    }

    public void ToggleGuakeVisibility()
    {
        if (IsVisible)
        {
            HideToTrayMode();
        }
        else
        {
            Show();
            WindowState = WindowState.Normal;
            Activate();
        }
    }

    private void HideToTrayMode()
    {
        Hide();
        TxtStatus.Text = "Ventana oculta en segundo plano (usá el ícono de bandeja para restaurar).";
    }

    private void RefreshTree()
    {
        var query = TxtSearch.Text?.Trim() ?? string.Empty;
        var roots = new ObservableCollection<ExplorerNode>();

        if (!string.IsNullOrWhiteSpace(query))
        {
            var matches = ConnectionValidator.SearchConnections(_workspace, query);
            foreach (var conn in matches)
            {
                roots.Add(CreateConnectionNode(conn));
            }
            ConnectionsTree.ItemsSource = roots;
            return;
        }

        BuildFolderNodes(null, roots);
        ConnectionsTree.ItemsSource = roots;
    }

    private void BuildFolderNodes(string? parentId, ObservableCollection<ExplorerNode> target)
    {
        var folders = ConnectionValidator.OrderFolders(
            _workspace.Folders.Where(f => f.ParentFolderId == parentId),
            _settings.FolderSortDirection);

        foreach (var folder in folders)
        {
            var node = new ExplorerNode
            {
                Id = folder.Id,
                IsFolder = true,
                Folder = folder,
                Icon = "📁",
                Label = folder.Name
            };
            BuildFolderNodes(folder.Id, node.Children);
            target.Add(node);
        }

        var conns = _workspace.Connections
            .Where(c => c.FolderId == parentId)
            .OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase);

        foreach (var conn in conns)
        {
            target.Add(CreateConnectionNode(conn));
        }
    }

    private static ExplorerNode CreateConnectionNode(ConnectionEntry conn)
    {
        var icon = conn.Protocol switch
        {
            ConnectionProtocol.Ssh => "🖥",
            ConnectionProtocol.Rdp => "🪟",
            ConnectionProtocol.Cmd => "⌨",
            _ => "🔌"
        };
        var subtitle = conn.Protocol == ConnectionProtocol.Cmd ? "(Shell)" : conn.Host;
        return new ExplorerNode
        {
            Id = conn.Id,
            IsFolder = false,
            Connection = conn,
            Icon = icon,
            Label = conn.Name,
            Subtitle = subtitle
        };
    }

    private string? GetSelectedFolderId()
    {
        if (ConnectionsTree.SelectedItem is ExplorerNode node)
        {
            return node.IsFolder ? node.Folder?.Id : node.Connection?.FolderId;
        }
        return null;
    }

    private async Task CreateFolderAsync(string? parentId)
    {
        var dlg = new FolderDialog(_workspace, null, parentId);
        var created = await dlg.ShowDialog<ConnectionFolder?>(this);
        if (created is null) return;

        _workspace.Folders.Add(created);
        _store.SaveWorkspace(_workspace);
        RefreshTree();
        TxtStatus.Text = $"Carpeta '{created.Name}' creada.";
    }

    private async Task CreateConnectionAsync(string? folderId)
    {
        var dlg = new ConnectionDialog(_workspace, _protector, null, folderId);
        var created = await dlg.ShowDialog<ConnectionEntry?>(this);
        if (created is null) return;

        _workspace.Connections.Add(created);
        _store.SaveWorkspace(_workspace);
        RefreshTree();
        TxtStatus.Text = $"Conexión '{created.Name}' guardada.";
    }

    private async Task EditSelectedNodeAsync()
    {
        if (ConnectionsTree.SelectedItem is not ExplorerNode node) return;

        if (node.IsFolder && node.Folder is not null)
        {
            var dlg = new FolderDialog(_workspace, node.Folder, node.Folder.ParentFolderId);
            var updated = await dlg.ShowDialog<ConnectionFolder?>(this);
            if (updated is null) return;

            var idx = _workspace.Folders.FindIndex(f => f.Id == updated.Id);
            if (idx >= 0) _workspace.Folders[idx] = updated;
        }
        else if (!node.IsFolder && node.Connection is not null)
        {
            var dlg = new ConnectionDialog(_workspace, _protector, node.Connection, node.Connection.FolderId);
            var updated = await dlg.ShowDialog<ConnectionEntry?>(this);
            if (updated is null) return;

            var idx = _workspace.Connections.FindIndex(c => c.Id == updated.Id);
            if (idx >= 0) _workspace.Connections[idx] = updated;
        }

        _store.SaveWorkspace(_workspace);
        RefreshTree();
    }

    private async Task DeleteSelectedNodeAsync()
    {
        if (ConnectionsTree.SelectedItem is not ExplorerNode node) return;

        if (node.IsFolder && node.Folder is not null)
        {
            ConnectionValidator.DeleteFolderRecursive(_workspace, node.Folder.Id);
            TxtStatus.Text = $"Carpeta '{node.Folder.Name}' eliminada.";
        }
        else if (!node.IsFolder && node.Connection is not null)
        {
            _workspace.Connections.RemoveAll(c => c.Id == node.Connection.Id);
            TxtStatus.Text = $"Conexión '{node.Connection.Name}' eliminada.";
        }

        _store.SaveWorkspace(_workspace);
        RefreshTree();
        await Task.CompletedTask;
    }

    private async Task OpenConnectionAsync(ConnectionEntry entry)
    {
        if (entry.Protocol == ConnectionProtocol.Cmd)
        {
            var shellControl = new LocalShellControl(entry, _settings);
            var tab = new SessionTabItem(entry, shellControl);
            AddAndActivateTab(tab);
            await shellControl.StartAsync();
            TxtStatus.Text = $"Shell local '{entry.Name}' iniciada.";
            return;
        }

        var username = entry.Username;
        var password = string.Empty;
        var hasStoredPassword = !string.IsNullOrEmpty(entry.ProtectedPassword)
                                && _protector.TryUnprotect(entry.ProtectedPassword, out password, out _);

        if (string.IsNullOrWhiteSpace(username) || !hasStoredPassword)
        {
            var prompt = new CredentialsPromptDialog(entry.Name, username);
            var creds = await prompt.ShowDialog<CredentialsResult?>(this);
            if (creds is null) return;
            username = creds.Username;
            password = creds.Password;
        }

        var runtimeEntry = new ConnectionEntry
        {
            Id = entry.Id,
            FolderId = entry.FolderId,
            Name = entry.Name,
            Protocol = entry.Protocol,
            Host = entry.Host,
            Port = entry.Port,
            Username = username,
            SshVersion = entry.SshVersion,
            Domain = entry.Domain
        };

        if (entry.Protocol == ConnectionProtocol.Rdp)
        {
            var (started, message) = UnixRdpLauncher.Launch(runtimeEntry, username, password);
            TxtStatus.Text = message;
            if (!started)
            {
                var info = new InputPromptDialog("Cliente RDP requerido", message, string.Empty);
                await info.ShowDialog<string?>(this);
            }
            return;
        }

        var sshControl = new SshSessionControl(runtimeEntry, password, _settings);
        var sshTab = new SessionTabItem(runtimeEntry, sshControl, sshControl.Disconnect);
        sshControl.StateChanged += (state, msg) =>
        {
            sshTab.StatusText = state.ToString();
            TxtStatus.Text = $"{runtimeEntry.Name}: {state}" + (string.IsNullOrWhiteSpace(msg) ? "" : $" ({msg})");
        };
        AddAndActivateTab(sshTab);
        await sshControl.ConnectAsync();
    }

    private void AddAndActivateTab(SessionTabItem tab)
    {
        _allTabs.Add(tab);
        _visibleTabs.Add(tab);
        ActivateTab(tab);
        UpdateHiddenTabsBadge();
    }

    private void ActivateTab(SessionTabItem? tab)
    {
        _activeTab = tab;
        if (tab is null)
        {
            ActiveSessionHost.Content = null;
            ActiveSessionHost.IsVisible = false;
            WelcomePanel.IsVisible = true;
        }
        else
        {
            ActiveSessionHost.Content = tab.ContentControl;
            ActiveSessionHost.IsVisible = true;
            WelcomePanel.IsVisible = false;
        }
    }

    private void CloseTab(SessionTabItem tab)
    {
        _visibleTabs.Remove(tab);
        _allTabs.Remove(tab);
        tab.Dispose();
        if (_activeTab == tab)
        {
            ActivateTab(_visibleTabs.LastOrDefault());
        }
        UpdateHiddenTabsBadge();
    }

    private void OnTabPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Control { Tag: SessionTabItem tab } && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            ActivateTab(tab);
        }
    }

    private void OnTabCloseButtonClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { Tag: SessionTabItem tab })
        {
            CloseTab(tab);
        }
    }

    private void OnTabContextMenuOpening(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (sender is not ContextMenu menu || menu.PlacementTarget is not Control { Tag: SessionTabItem tab })
            return;

        if (menu.Items.Count >= 2)
        {
            if (menu.Items[0] is MenuItem sftpItem)
                sftpItem.IsVisible = tab.Entry.Protocol == ConnectionProtocol.Ssh;
            if (menu.Items[1] is MenuItem hideItem)
                hideItem.IsVisible = tab.Entry.Protocol == ConnectionProtocol.Cmd;
        }
    }

    private async void OnTabToggleSftpClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { Tag: SessionTabItem tab } && tab.ContentControl is SshSessionControl ssh)
        {
            ActivateTab(tab);
            await ssh.ToggleSftpAsync();
        }
    }

    private void OnTabHideBackgroundClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { Tag: SessionTabItem tab } && tab.Entry.Protocol == ConnectionProtocol.Cmd)
        {
            tab.IsHiddenInBackground = true;
            _visibleTabs.Remove(tab);
            if (_activeTab == tab)
                ActivateTab(_visibleTabs.LastOrDefault());
            UpdateHiddenTabsBadge();
            TxtStatus.Text = $"'{tab.Title}' oculta en segundo plano.";
        }
    }

    private async void OnTabReconnectClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { Tag: SessionTabItem tab })
            return;

        if (tab.ContentControl is LocalShellControl shell)
        {
            ActivateTab(tab);
            await shell.ReconnectAsync();
            TxtStatus.Text = $"Shell local '{tab.Title}' reconectada.";
            return;
        }

        if (tab.ContentControl is not SshSessionControl ssh)
            return;

        var configuredEntry = _workspace.Connections.FirstOrDefault(c => c.Id == tab.Entry.Id) ?? tab.Entry;
        var username = configuredEntry.Username;
        var password = string.Empty;
        var hasStoredPassword = !string.IsNullOrEmpty(configuredEntry.ProtectedPassword)
                                && _protector.TryUnprotect(configuredEntry.ProtectedPassword, out password, out _);

        if (string.IsNullOrWhiteSpace(username) || !hasStoredPassword)
        {
            var prompt = new CredentialsPromptDialog(configuredEntry.Name, username);
            var creds = await prompt.ShowDialog<CredentialsResult?>(this);
            if (creds is null) return;
            username = creds.Username;
            password = creds.Password;
        }

        var runtimeEntry = new ConnectionEntry
        {
            Id = configuredEntry.Id,
            FolderId = configuredEntry.FolderId,
            Name = configuredEntry.Name,
            Protocol = configuredEntry.Protocol,
            Host = configuredEntry.Host,
            Port = configuredEntry.Port,
            Username = username,
            SshVersion = configuredEntry.SshVersion,
            Domain = configuredEntry.Domain
        };

        tab.Entry = runtimeEntry;
        tab.Title = runtimeEntry.Name;
        ActivateTab(tab);
        await ssh.ReconnectAsync(runtimeEntry, password);
        TxtStatus.Text = $"'{runtimeEntry.Name}' reconectado.";
    }

    private void OnTabCloseClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { Tag: SessionTabItem tab })
            CloseTab(tab);
    }

    private void UpdateHiddenTabsBadge()
    {
        var hidden = _allTabs.Where(t => t.IsHiddenInBackground).ToList();
        BtnHiddenTabs.IsVisible = hidden.Count > 0;
        BtnHiddenTabs.Content = $"👻 Ocultas ({hidden.Count})";
    }

    private void ShowHiddenTabsMenu()
    {
        var hidden = _allTabs.Where(t => t.IsHiddenInBackground).ToList();
        if (hidden.Count == 0) return;

        var menu = new ContextMenu();
        foreach (var tab in hidden)
        {
            var item = new MenuItem { Header = $"Restaurar: {tab.Title}" };
            item.Click += (_, _) =>
            {
                tab.IsHiddenInBackground = false;
                if (!_visibleTabs.Contains(tab))
                    _visibleTabs.Add(tab);
                ActivateTab(tab);
                UpdateHiddenTabsBadge();
            };
            menu.Items.Add(item);
        }
        menu.Open(BtnHiddenTabs);
    }

    private void ToggleSortDirection()
    {
        _settings.FolderSortDirection = _settings.FolderSortDirection == FolderSortDirection.NameAsc
            ? FolderSortDirection.NameDesc
            : FolderSortDirection.NameAsc;
        _store.SaveSettings(_settings);
        UpdateSortButtonLabel();
        RefreshTree();
    }

    private void UpdateSortButtonLabel()
    {
        BtnSort.Content = _settings.FolderSortDirection == FolderSortDirection.NameAsc
            ? "Orden: A→Z"
            : "Orden: Z→A";
    }

    private async Task OpenSettingsAsync()
    {
        var dlg = new SettingsDialog(_settings);
        var updated = await dlg.ShowDialog<AppSettings?>(this);
        if (updated is null) return;

        _settings = updated;
        _store.SaveSettings(_settings);

        foreach (var tab in _allTabs)
        {
            if (tab.ContentControl is SshSessionControl ssh)
                ssh.ApplyTheme(_settings);
            else if (tab.ContentControl is LocalShellControl shell)
                shell.ApplyTheme(_settings);
        }
        TxtStatus.Text = $"Tema aplicado: {_settings.TerminalThemeId} ({_settings.TerminalFontFamily}, {_settings.TerminalFontSize:0.#}pt)";
    }

    private async Task ExportWorkspaceAsync()
    {
        var save = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Exportar conexiones",
            SuggestedFileName = "sshminator-workspace.json",
            DefaultExtension = "json"
        });
        var path = save?.TryGetLocalPath();
        if (string.IsNullOrWhiteSpace(path)) return;

        _store.ExportWorkspace(_workspace, path);
        TxtStatus.Text = $"Workspace exportado a {Path.GetFileName(path)}.";
    }

    private async Task ImportWorkspaceAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Importar conexiones",
            AllowMultiple = false
        });
        var path = files.FirstOrDefault()?.TryGetLocalPath();
        if (string.IsNullOrWhiteSpace(path)) return;

        var imported = _store.ImportWorkspace(path);
        var addedCount = ConnectionValidator.MergeWorkspace(_workspace, imported);
        _store.SaveWorkspace(_workspace);
        RefreshTree();
        TxtStatus.Text = $"Importado: +{addedCount} conexiones.";
    }

    // Drag & Drop handlers
    private void OnTreePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(ConnectionsTree).Properties.IsLeftButtonPressed)
        {
            _dragCandidate = null;
            return;
        }
        _dragStartPoint = e.GetPosition(ConnectionsTree);
        _dragCandidate = FindNodeFromSource(e.Source);
    }

    private async void OnTreePointerMoved(object? sender, PointerEventArgs e)
    {
        if (_dragCandidate is null || !e.GetCurrentPoint(ConnectionsTree).Properties.IsLeftButtonPressed)
            return;

        var pos = e.GetPosition(ConnectionsTree);
        if (Math.Abs(pos.X - _dragStartPoint.X) < 6 && Math.Abs(pos.Y - _dragStartPoint.Y) < 6)
            return;

        var node = _dragCandidate;
        _dragCandidate = null;

        var data = new DataObject();
        data.Set(DragDataFormat, node);
        await DragDrop.DoDragDrop(e, data, DragDropEffects.Move);
    }

    private void OnTreeDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = e.Data.Contains(DragDataFormat) ? DragDropEffects.Move : DragDropEffects.None;
    }

    private void OnTreeDrop(object? sender, DragEventArgs e)
    {
        if (e.Data.Get(DragDataFormat) is not ExplorerNode dragged) return;
        var targetNode = FindNodeFromSource(e.Source);
        string? targetFolderId = targetNode is null
            ? null
            : (targetNode.IsFolder ? targetNode.Folder?.Id : targetNode.Connection?.FolderId);

        ApplyDropMove(dragged, targetFolderId);
        e.Handled = true;
    }

    private void OnRootDrop(object? sender, DragEventArgs e)
    {
        if (e.Handled || e.Data.Get(DragDataFormat) is not ExplorerNode dragged) return;
        ApplyDropMove(dragged, null);
        e.Handled = true;
    }

    private void ApplyDropMove(ExplorerNode dragged, string? targetFolderId)
    {
        if (dragged.IsFolder && dragged.Folder is not null)
        {
            if (ConnectionValidator.MoveFolder(_workspace, dragged.Folder.Id, targetFolderId))
            {
                _store.SaveWorkspace(_workspace);
                RefreshTree();
                TxtStatus.Text = $"Carpeta '{dragged.Folder.Name}' movida.";
            }
        }
        else if (!dragged.IsFolder && dragged.Connection is not null)
        {
            if (ConnectionValidator.MoveConnection(_workspace, dragged.Connection.Id, targetFolderId))
            {
                _store.SaveWorkspace(_workspace);
                RefreshTree();
                TxtStatus.Text = $"Conexión '{dragged.Connection.Name}' movida.";
            }
        }
    }

    private static ExplorerNode? FindNodeFromSource(object? source)
    {
        var current = source as StyledElement;
        while (current is not null)
        {
            if (current.DataContext is ExplorerNode node)
                return node;
            current = current.Parent;
        }
        return null;
    }
}
