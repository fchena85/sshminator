using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using SSHminator.App.Controls;
using SSHminator.App.Interop;
using SSHminator.App.Services;
using SSHminator.Core.Models;
using SSHminator.Core.Services;
using SSHminator.Core.SSH;

namespace SSHminator.App.Views;

public sealed class FolderNodeVm
{
    public ConnectionFolder Folder { get; }
    public string Id => Folder.Id;
    public string Name => Folder.Name;
    public string AccentColor => Folder.AccentColor;
    public bool IsExpanded
    {
        get => Folder.IsExpanded;
        set => Folder.IsExpanded = value;
    }
    public ObservableCollection<object> Children { get; } = new();
    public int TotalCount { get; set; }

    public FolderNodeVm(ConnectionFolder folder) => Folder = folder;
}

public sealed class ConnectionNodeVm
{
    public ConnectionEntry Entry { get; }
    public string Id => Entry.Id;
    public string Name => Entry.Name;
    public ConnectionProtocol Protocol => Entry.Protocol;
    public string Endpoint => Entry.Protocol == ConnectionProtocol.Cmd
        ? (!string.IsNullOrWhiteSpace(Entry.CmdWorkingDirectory)
            ? Entry.CmdWorkingDirectory
            : string.IsNullOrWhiteSpace(Entry.CmdStartupCommands) ? "cmd.exe (Local)" : "cmd.exe (Batch)")
        : string.IsNullOrWhiteSpace(Entry.Username)
            ? $"{Entry.Host}:{Entry.Port}"
            : $"{Entry.Username}@{Entry.Host}:{Entry.Port}";

    public ConnectionNodeVm(ConnectionEntry entry) => Entry = entry;
}

public partial class MainWindow : Window
{
    private readonly WorkspaceStore _store;
    private readonly DpapiSecretProtector _protector;
    private readonly GlobalHotkeyService _hotkeyService;
    private readonly GuakeWindowController _guakeController;
    private readonly SystemTrayService _trayService;

    private WorkspaceData _workspace;
    private AppSettings _settings;
    private readonly ObservableCollection<SessionTabItem> _tabs = new();
    private SessionTabItem? _activeTab;
    private string? _selectedFolderId;
    private System.Windows.Point _dragStartPoint;
    private object? _draggedTreeNode;
    private bool _exiting;

    public MainWindow()
    {
        InitializeComponent();

        _store = new WorkspaceStore(PortablePaths.DataDirectory);
        _settings = _store.LoadSettings();
        _workspace = _store.LoadWorkspace();
        _protector = new DpapiSecretProtector { UseDpapi = _settings.ProtectPasswordsWithDpapi };

        SessionTabsBar.ItemsSource = _tabs;

        _guakeController = new GuakeWindowController(this, () => _settings);
        _hotkeyService = new GlobalHotkeyService();
        _hotkeyService.HotkeyPressed += () => Dispatcher.BeginInvoke(_guakeController.Toggle);

        _trayService = new SystemTrayService();
        _trayService.ToggleRequested += () => Dispatcher.BeginInvoke(_guakeController.Toggle);
        _trayService.NewConnectionRequested += () => Dispatcher.BeginInvoke(() =>
        {
            _guakeController.SlideDownAndShow();
            OpenNewConnectionDialog(ConnectionProtocol.Ssh, _selectedFolderId);
        });
        _trayService.SettingsRequested += () => Dispatcher.BeginInvoke(() =>
        {
            _guakeController.SlideDownAndShow();
            OpenSettingsDialog();
        });
        _trayService.ExitRequested += () => Dispatcher.BeginInvoke(ExitApplication);

        Deactivated += (_, _) => _guakeController.HandleDeactivated();
        Closing += OnWindowClosing;

        // Ensure native HWND exists so RegisterHotKey works even before first Show()
        var helper = new WindowInteropHelper(this);
        helper.EnsureHandle();
        NativeMethods.ApplyDarkWindowChrome(helper.Handle);

        _hotkeyService.Attach(this);
        RegisterConfiguredHotkey(showErrorBalloon: true);

        ApplySettingsToUI();
        RebuildTree();
        UpdateHomeDashboard();
        UpdateTabSelectionVisuals();

        if (!_settings.StartMinimizedToTray)
        {
            _guakeController.SlideDownAndShow();
        }
        else
        {
            _trayService.ShowBalloon(
                "SSHminator iniciado",
                $"Presioná {_settings.Hotkey} para desplegar la consola.");
        }
    }

    public void ShowFromExternalSignal() => _guakeController.SlideDownAndShow();

    private void RegisterConfiguredHotkey(bool showErrorBalloon)
    {
        if (_hotkeyService.TryRegister(_settings.Hotkey, out var err))
        {
            HotkeyPillText.Text = _hotkeyService.CurrentHotkey;
            DashboardHotkeyRun.Text = _hotkeyService.CurrentHotkey;
            _trayService.UpdateHotkeyLabel(_hotkeyService.CurrentHotkey);
        }
        else if (showErrorBalloon && !string.IsNullOrEmpty(err))
        {
            HotkeyPillText.Text = _settings.Hotkey;
            _trayService.ShowBalloon("Atajo global en conflicto", err, System.Windows.Forms.ToolTipIcon.Warning);
        }
    }

    private void ApplySettingsToUI()
    {
        PinBtn.Content = _settings.PinWindow ? "📌 Fijado" : "📌 Fijar";
        PinBtn.Foreground = _settings.PinWindow
            ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(56, 189, 248))
            : new SolidColorBrush(System.Windows.Media.Color.FromRgb(143, 161, 189));

        if (_settings.SidebarCollapsed)
        {
            SidebarColumn.Width = new GridLength(0);
            SidebarColumn.MinWidth = 0;
            SplitterColumn.Width = new GridLength(0);
            SidebarPanel.Visibility = Visibility.Collapsed;
            SidebarSplitter.Visibility = Visibility.Collapsed;
        }
        else
        {
            SidebarColumn.MinWidth = 210;
            SidebarColumn.Width = new GridLength(_settings.SidebarWidth);
            SplitterColumn.Width = new GridLength(4);
            SidebarPanel.Visibility = Visibility.Visible;
            SidebarSplitter.Visibility = Visibility.Visible;
        }

        HotkeyPillText.Text = _settings.Hotkey;
        DashboardHotkeyRun.Text = _settings.Hotkey;
        _trayService.UpdateHotkeyLabel(_settings.Hotkey);
        UpdateSortButtonUi();
    }

    private void UpdateSortButtonUi()
    {
        var isDesc = _settings.FolderSortDirection == FolderSortDirection.NameDesc;
        SortFoldersBtn.Content = isDesc ? "Z↓A" : "A↓Z";
        SortFoldersBtn.ToolTip = isDesc
            ? "Carpetas ordenadas Z → A (clic para ordenar A → Z)"
            : "Carpetas ordenadas A → Z (clic para ordenar Z → A)";
    }

    private void RebuildTree()
    {
        var query = SearchBox.Text?.Trim();
        var isFiltering = !string.IsNullOrEmpty(query);
        ClearSearchBtn.Visibility = isFiltering ? Visibility.Visible : Visibility.Collapsed;
        SearchPlaceholder.Visibility = isFiltering ? Visibility.Collapsed : Visibility.Visible;

        var rootItems = new ObservableCollection<object>();

        if (isFiltering)
        {
            var matches = ConnectionValidator.SearchConnections(_workspace, query);
            foreach (var conn in matches)
                rootItems.Add(new ConnectionNodeVm(conn));
        }
        else
        {
            var folderVms = ConnectionValidator
                .OrderFolders(_workspace.Folders, _settings.FolderSortDirection)
                .ToDictionary(f => f.Id, f => new FolderNodeVm(f));

            foreach (var fvm in folderVms.Values)
            {
                if (fvm.Folder.ParentFolderId != null && folderVms.TryGetValue(fvm.Folder.ParentFolderId, out var parent))
                    parent.Children.Add(fvm);
                else
                    rootItems.Add(fvm);
            }

            foreach (var conn in _workspace.Connections
                         .OrderBy(c => c.SortOrder)
                         .ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase))
            {
                var cvm = new ConnectionNodeVm(conn);
                if (conn.FolderId != null && folderVms.TryGetValue(conn.FolderId, out var parent))
                    parent.Children.Add(cvm);
                else
                    rootItems.Add(cvm);
            }

            foreach (var fvm in folderVms.Values)
                fvm.TotalCount = CountConnectionsRecursive(fvm);
        }

        ConnectionsTree.ItemsSource = rootItems;
        EmptyTreeHint.Visibility = rootItems.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        SidebarStatsText.Text = $"{_workspace.Folders.Count} carpetas · {_workspace.Connections.Count} servidores";
        UpdateHomeDashboard();
    }

    private static int CountConnectionsRecursive(FolderNodeVm folder)
    {
        int count = 0;
        foreach (var child in folder.Children)
        {
            if (child is ConnectionNodeVm) count++;
            else if (child is FolderNodeVm sub) count += CountConnectionsRecursive(sub);
        }
        return count;
    }

    private void UpdateHomeDashboard()
    {
        StatFolders.Text = _workspace.Folders.Count.ToString();
        StatSsh.Text = _workspace.Connections.Count(c => c.Protocol == ConnectionProtocol.Ssh).ToString();
        StatRdp.Text = _workspace.Connections.Count(c => c.Protocol == ConnectionProtocol.Rdp).ToString();
        StatActive.Text = _tabs.Count.ToString();

        var recents = _workspace.Connections
            .OrderByDescending(c => c.LastConnectedAt ?? DateTimeOffset.MinValue)
            .ThenByDescending(c => c.ConnectCount)
            .ThenBy(c => c.Name)
            .Take(6)
            .Select(c => new ConnectionNodeVm(c))
            .ToList();

        RecentConnectionsList.ItemsSource = recents;
        NoRecentsText.Visibility = recents.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        TopStatusText.Text = _tabs.Count > 0 ? $"{_tabs.Count} sesión(es) abierta(s)" : string.Empty;
    }

    private void OpenConnection(ConnectionEntry entry, bool forceNewInstance = true)
    {
        if (!forceNewInstance)
        {
            var existing = _tabs.FirstOrDefault(t => t.Connection.Id == entry.Id);
            if (existing != null)
            {
                ActivateTab(existing);
                return;
            }
        }

        if (!TryResolveSessionCredentials(entry, out var sessionEntry, out var password, out var warning))
            return;

        System.Windows.Controls.UserControl view;
        SessionTabItem? tabRef = null;

        if (sessionEntry.Protocol == ConnectionProtocol.Ssh)
        {
            var sshCtrl = new SshTerminalControl(sessionEntry, password, _settings, warning);
            sshCtrl.SuppressBlurRequested += _guakeController.SetSuppressBlurHide;
            sshCtrl.StateChanged += (state, msg) =>
            {
                if (tabRef != null)
                {
                    tabRef.State = state;
                    tabRef.StatusText = msg ?? state.ToString();
                }
            };
            view = sshCtrl;
            tabRef = new SessionTabItem(sessionEntry, view, sshCtrl.Dispose);
        }
        else if (sessionEntry.Protocol == ConnectionProtocol.Cmd)
        {
            var cmdCtrl = new CmdTerminalControl(sessionEntry, _settings);
            cmdCtrl.StateChanged += (state, msg) =>
            {
                if (tabRef != null)
                {
                    tabRef.State = state;
                    tabRef.StatusText = msg ?? state.ToString();
                }
            };
            view = cmdCtrl;
            tabRef = new SessionTabItem(sessionEntry, view, cmdCtrl.Dispose);
        }
        else
        {
            var rdpCtrl = new RdpSessionControl(sessionEntry, password, warning);
            rdpCtrl.StateChanged += (state, msg) =>
            {
                if (tabRef != null)
                {
                    tabRef.State = state;
                    tabRef.StatusText = msg ?? state.ToString();
                }
            };
            view = rdpCtrl;
            tabRef = new SessionTabItem(sessionEntry, view, rdpCtrl.Dispose);
        }

        // Track stats only for saved workspace connections
        if (_workspace.Connections.Contains(entry))
        {
            entry.ConnectCount++;
            entry.LastConnectedAt = DateTimeOffset.UtcNow;
            _store.SaveWorkspace(_workspace);
        }

        _tabs.Add(tabRef);
        SessionHostGrid.Children.Add(view);
        ActivateTab(tabRef);
        UpdateHomeDashboard();
    }

    private void ActivateTab(SessionTabItem? tab)
    {
        _activeTab = tab;

        foreach (var t in _tabs)
        {
            var isTarget = t == tab;
            t.IsActive = isTarget;
            t.View.Visibility = isTarget ? Visibility.Visible : Visibility.Collapsed;
        }

        if (tab == null)
        {
            HomeDashboard.Visibility = Visibility.Visible;
            SessionHostGrid.Visibility = Visibility.Collapsed;
        }
        else
        {
            HomeDashboard.Visibility = Visibility.Collapsed;
            SessionHostGrid.Visibility = Visibility.Visible;
            if (tab.View is SshTerminalControl ssh)
                Dispatcher.BeginInvoke(ssh.FocusTerminal);
            else if (tab.View is CmdTerminalControl cmd)
                Dispatcher.BeginInvoke(cmd.FocusTerminal);
        }

        UpdateTabSelectionVisuals();
    }

    private void UpdateTabSelectionVisuals()
    {
        var isHome = _activeTab == null;
        HomeTabBtn.Background = isHome
            ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(10, 15, 26))
            : new SolidColorBrush(System.Windows.Media.Color.FromRgb(18, 26, 43));
        HomeTabBtn.Foreground = isHome
            ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(241, 245, 249))
            : new SolidColorBrush(System.Windows.Media.Color.FromRgb(143, 161, 189));
    }

    private void CloseTab(SessionTabItem tab)
    {
        if (_settings.ConfirmBeforeClosingActiveTabs && tab.State == SessionState.Connected)
        {
            _guakeController.SetSuppressBlurHide(true);
            var answer = System.Windows.MessageBox.Show(
                this,
                $"¿Cerrar la sesión activa con \"{tab.Title}\"?",
                "Cerrar sesión",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            _guakeController.SetSuppressBlurHide(false);
            if (answer != MessageBoxResult.Yes)
                return;
        }

        var idx = _tabs.IndexOf(tab);
        _tabs.Remove(tab);
        SessionHostGrid.Children.Remove(tab.View);
        tab.Dispose();

        if (_activeTab == tab)
        {
            var visibleTabs = _tabs.Where(t => !t.IsHiddenInBackground).ToList();
            if (visibleTabs.Count > 0)
                ActivateTab(visibleTabs[Math.Clamp(idx - 1, 0, visibleTabs.Count - 1)]);
            else
                ActivateTab(null);
        }

        UpdateHiddenTabsIndicator();
        UpdateHomeDashboard();
    }

    private void OpenNewFolderDialog(string? parentId)
    {
        _guakeController.SetSuppressBlurHide(true);
        try
        {
            var dlg = new FolderDialog(_workspace, editing: null, defaultParentId: parentId) { Owner = this };
            if (dlg.ShowDialog() == true)
            {
                _workspace.Folders.Add(dlg.ResultFolder);
                _store.SaveWorkspace(_workspace);
                RebuildTree();
            }
        }
        finally
        {
            _guakeController.SetSuppressBlurHide(false);
        }
    }

    private void OpenEditFolderDialog(ConnectionFolder folder)
    {
        _guakeController.SetSuppressBlurHide(true);
        try
        {
            var dlg = new FolderDialog(_workspace, editing: folder) { Owner = this };
            if (dlg.ShowDialog() == true)
            {
                _store.SaveWorkspace(_workspace);
                RebuildTree();
            }
        }
        finally
        {
            _guakeController.SetSuppressBlurHide(false);
        }
    }

    private void OpenNewConnectionDialog(ConnectionProtocol protocol, string? folderId)
    {
        _guakeController.SetSuppressBlurHide(true);
        try
        {
            var dlg = new ConnectionDialog(_workspace, _protector, editing: null, defaultFolderId: folderId, initialProtocol: protocol)
            {
                Owner = this
            };
            if (dlg.ShowDialog() == true)
            {
                dlg.ResultEntry.SortOrder = _workspace.Connections.Count;
                _workspace.Connections.Add(dlg.ResultEntry);
                _store.SaveWorkspace(_workspace);
                RebuildTree();

                if (dlg.ConnectAfterSave)
                    OpenConnection(dlg.ResultEntry);
            }
        }
        finally
        {
            _guakeController.SetSuppressBlurHide(false);
        }
    }

    private void OpenEditConnectionDialog(ConnectionEntry entry)
    {
        _guakeController.SetSuppressBlurHide(true);
        try
        {
            var dlg = new ConnectionDialog(_workspace, _protector, editing: entry) { Owner = this };
            if (dlg.ShowDialog() == true)
            {
                _store.SaveWorkspace(_workspace);
                RebuildTree();

                if (dlg.ConnectAfterSave)
                    OpenConnection(entry);
            }
        }
        finally
        {
            _guakeController.SetSuppressBlurHide(false);
        }
    }

    private void OpenSettingsDialog()
    {
        _guakeController.SetSuppressBlurHide(true);
        try
        {
            var dlg = new SettingsDialog(
                _settings,
                exportAction: path => _store.ExportWorkspace(_workspace, path),
                importAction: path =>
                {
                    var incoming = _store.ImportWorkspace(path);
                    var count = ConnectionValidator.MergeWorkspace(_workspace, incoming);
                    _store.SaveWorkspace(_workspace);
                    RebuildTree();
                    System.Windows.MessageBox.Show(this, $"Se importaron {count} conexión(es) nueva(s).", "SSHminator",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                })
            { Owner = this };

            if (dlg.ShowDialog() == true && dlg.Saved)
            {
                _protector.UseDpapi = _settings.ProtectPasswordsWithDpapi;
                _store.SaveSettings(_settings);
                RegisterConfiguredHotkey(showErrorBalloon: true);
                ApplySettingsToUI();
                _guakeController.ApplyLiveGeometry();

                foreach (var tab in _tabs)
                {
                    if (tab.View is SshTerminalControl ssh)
                        ssh.ApplySettings(_settings);
                    else if (tab.View is CmdTerminalControl cmd)
                        cmd.ApplySettings(_settings);
                }
            }
        }
        finally
        {
            _guakeController.SetSuppressBlurHide(false);
        }
    }

    private void DeleteFolder(ConnectionFolder folder)
    {
        _guakeController.SetSuppressBlurHide(true);
        try
        {
            var res = System.Windows.MessageBox.Show(
                this,
                $"¿Eliminar la carpeta \"{folder.Name}\" y todo su contenido (subcarpetas y servidores)?",
                "Eliminar carpeta",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (res == MessageBoxResult.Yes)
            {
                ConnectionValidator.DeleteFolderRecursive(_workspace, folder.Id);
                _store.SaveWorkspace(_workspace);
                if (_selectedFolderId == folder.Id) _selectedFolderId = null;
                RebuildTree();
            }
        }
        finally
        {
            _guakeController.SetSuppressBlurHide(false);
        }
    }

    private void DeleteConnection(ConnectionEntry entry)
    {
        _guakeController.SetSuppressBlurHide(true);
        try
        {
            var res = System.Windows.MessageBox.Show(
                this,
                $"¿Eliminar el servidor \"{entry.Name}\" ({entry.Host}:{entry.Port})?",
                "Eliminar conexión",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (res == MessageBoxResult.Yes)
            {
                _workspace.Connections.Remove(entry);
                _store.SaveWorkspace(_workspace);
                RebuildTree();
            }
        }
        finally
        {
            _guakeController.SetSuppressBlurHide(false);
        }
    }

    private void ExitApplication()
    {
        _exiting = true;
        foreach (var tab in _tabs.ToList())
            tab.Dispose();
        _tabs.Clear();
        _store.SaveWorkspace(_workspace);
        _store.SaveSettings(_settings);
        _hotkeyService.Dispose();
        _trayService.Dispose();
        Close();
        System.Windows.Application.Current.Shutdown();
    }

    private void OnWindowClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!_exiting)
        {
            e.Cancel = true;
            _guakeController.SlideUpAndHide();
        }
    }

    // ---- UI Event Handlers ----

    private void ToggleSidebar_Click(object sender, RoutedEventArgs e)
    {
        _settings.SidebarCollapsed = !_settings.SidebarCollapsed;
        _store.SaveSettings(_settings);
        ApplySettingsToUI();
    }

    private void SidebarSplitter_DragCompleted(object sender, System.Windows.Controls.Primitives.DragCompletedEventArgs e)
    {
        if (!_settings.SidebarCollapsed && SidebarColumn.ActualWidth >= 210)
        {
            _settings.SidebarWidth = SidebarColumn.ActualWidth;
            _store.SaveSettings(_settings);
        }
    }

    private void TogglePin_Click(object sender, RoutedEventArgs e)
    {
        _settings.PinWindow = !_settings.PinWindow;
        _store.SaveSettings(_settings);
        ApplySettingsToUI();
    }

    private void Settings_Click(object sender, RoutedEventArgs e) => OpenSettingsDialog();
    private void HideWindow_Click(object sender, RoutedEventArgs e) => _guakeController.SlideUpAndHide();
    private void HideHandle_Click(object sender, MouseButtonEventArgs e) => _guakeController.SlideUpAndHide();
    private void ExitMenuOrHide_Click(object sender, RoutedEventArgs e) => _guakeController.SlideUpAndHide();

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => RebuildTree();
    private void ClearSearch_Click(object sender, RoutedEventArgs e) => SearchBox.Text = string.Empty;

    private void NewConnection_Click(object sender, RoutedEventArgs e) =>
        OpenNewConnectionDialog(ConnectionProtocol.Ssh, _selectedFolderId);
    private void NewSsh_Click(object sender, RoutedEventArgs e) =>
        OpenNewConnectionDialog(ConnectionProtocol.Ssh, _selectedFolderId);
    private void NewRdp_Click(object sender, RoutedEventArgs e) =>
        OpenNewConnectionDialog(ConnectionProtocol.Rdp, _selectedFolderId);
    private void NewCmd_Click(object sender, RoutedEventArgs e) =>
        OpenNewConnectionDialog(ConnectionProtocol.Cmd, _selectedFolderId);
    private void QuickCmd_Click(object sender, RoutedEventArgs e) =>
        OpenConnection(new ConnectionEntry
        {
            Name = "CMD Local",
            Protocol = ConnectionProtocol.Cmd,
            Host = "localhost",
            Port = 0,
            Username = Environment.UserName
        }, forceNewInstance: true);
    private void NewFolder_Click(object sender, RoutedEventArgs e) =>
        OpenNewFolderDialog(_selectedFolderId);

    private void ToggleFolderSort_Click(object sender, RoutedEventArgs e)
    {
        _settings.FolderSortDirection = _settings.FolderSortDirection == FolderSortDirection.NameAsc
            ? FolderSortDirection.NameDesc
            : FolderSortDirection.NameAsc;
        _store.SaveSettings(_settings);
        UpdateSortButtonUi();
        RebuildTree();
    }

    private void ConnectionsTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        _selectedFolderId = e.NewValue switch
        {
            FolderNodeVm f => f.Id,
            ConnectionNodeVm c => c.Entry.FolderId,
            _ => null
        };
    }

    private void ConnectionsTree_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragStartPoint = e.GetPosition(null);
        _draggedTreeNode = null;

        if (!string.IsNullOrWhiteSpace(SearchBox.Text))
            return;

        if (e.OriginalSource is not DependencyObject dep)
            return;

        // Do not hijack clicks on the quick-connect button or folder expand arrow
        if (FindAncestor<System.Windows.Controls.Primitives.ButtonBase>(dep) != null)
            return;

        var item = FindAncestor<TreeViewItem>(dep);
        if (item != null && item.DataContext is FolderNodeVm or ConnectionNodeVm)
            _draggedTreeNode = item.DataContext;
    }

    private void ConnectionsTree_PreviewMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _draggedTreeNode == null)
            return;

        var currentPos = e.GetPosition(null);
        var diff = _dragStartPoint - currentPos;

        if (Math.Abs(diff.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(diff.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        var payload = _draggedTreeNode;
        _draggedTreeNode = null;

        _guakeController.SetSuppressBlurHide(true);
        try
        {
            var dataObj = new System.Windows.DataObject("SSHminatorTreeNode", payload);
            DragDrop.DoDragDrop(ConnectionsTree, dataObj, System.Windows.DragDropEffects.Move);
        }
        finally
        {
            _guakeController.SetSuppressBlurHide(false);
        }
    }

    private void ConnectionsTree_DragOver(object sender, System.Windows.DragEventArgs e)
    {
        if (!e.Data.GetDataPresent("SSHminatorTreeNode") || !string.IsNullOrWhiteSpace(SearchBox.Text))
        {
            e.Effects = System.Windows.DragDropEffects.None;
            e.Handled = true;
            return;
        }

        var dragged = e.Data.GetData("SSHminatorTreeNode");
        var targetFolderId = ResolveTargetFolderId(e.OriginalSource as DependencyObject);

        bool canDrop = dragged switch
        {
            FolderNodeVm f => !string.Equals(f.Folder.ParentFolderId, targetFolderId, StringComparison.Ordinal) &&
                              !ConnectionValidator.WouldCreateCycle(_workspace, f.Id, targetFolderId),
            ConnectionNodeVm c => !string.Equals(c.Entry.FolderId, targetFolderId, StringComparison.Ordinal),
            _ => false
        };

        e.Effects = canDrop ? System.Windows.DragDropEffects.Move : System.Windows.DragDropEffects.None;
        e.Handled = true;
    }

    private void ConnectionsTree_Drop(object sender, System.Windows.DragEventArgs e)
    {
        if (!e.Data.GetDataPresent("SSHminatorTreeNode") || !string.IsNullOrWhiteSpace(SearchBox.Text))
            return;

        var dragged = e.Data.GetData("SSHminatorTreeNode");
        var targetFolderId = ResolveTargetFolderId(e.OriginalSource as DependencyObject);
        bool changed = false;

        if (dragged is FolderNodeVm f)
        {
            changed = ConnectionValidator.MoveFolder(_workspace, f.Id, targetFolderId);
        }
        else if (dragged is ConnectionNodeVm c)
        {
            changed = ConnectionValidator.MoveConnection(_workspace, c.Id, targetFolderId);
        }

        if (changed)
        {
            _store.SaveWorkspace(_workspace);
            RebuildTree();
        }
        e.Handled = true;
    }

    private static string? ResolveTargetFolderId(DependencyObject? source)
    {
        var tvi = source == null ? null : FindAncestor<TreeViewItem>(source);
        return tvi?.DataContext switch
        {
            FolderNodeVm f => f.Id,
            ConnectionNodeVm c => c.Entry.FolderId,
            _ => null // Empty area drops into Root
        };
    }

    private static T? FindAncestor<T>(DependencyObject current) where T : DependencyObject
    {
        while (current != null)
        {
            if (current is T match)
                return match;
            current = VisualTreeHelper.GetParent(current);
        }
        return null;
    }

    private void ConnectionNode_Click(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2 && sender is FrameworkElement fe && fe.Tag is ConnectionNodeVm vm)
        {
            OpenConnection(vm.Entry, forceNewInstance: true);
            e.Handled = true;
        }
    }

    private void QuickConnectButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is ConnectionNodeVm vm)
            OpenConnection(vm.Entry, forceNewInstance: true);
    }

    private void RecentCard_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is ConnectionNodeVm vm)
            OpenConnection(vm.Entry, forceNewInstance: true);
    }

    private void TreeNode_RightClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement fe)
        {
            if (fe.Tag is FolderNodeVm f) _selectedFolderId = f.Id;
            else if (fe.Tag is ConnectionNodeVm c) _selectedFolderId = c.Entry.FolderId;
        }
    }

    private void ShowHome_Click(object sender, RoutedEventArgs e) => ActivateTab(null);

    private void TabHeader_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is SessionTabItem tab)
            ActivateTab(tab);
    }

    private void CloseTab_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is SessionTabItem tab)
            CloseTab(tab);
    }

    private static SessionTabItem? GetTabFromMenuItem(object sender)
    {
        if (sender is MenuItem mi &&
            mi.Parent is ContextMenu cm &&
            cm.PlacementTarget is FrameworkElement fe &&
            fe.Tag is SessionTabItem tab)
        {
            return tab;
        }
        return null;
    }

    private void TabContextMenu_Opening(object sender, ContextMenuEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.Tag is not SessionTabItem tab || fe.ContextMenu == null)
            return;

        bool isSsh = tab.Protocol == ConnectionProtocol.Ssh && tab.View is SshTerminalControl;
        bool sftpOpen = tab.View is SshTerminalControl ssh && ssh.IsSftpOpen;
        bool isCmd = tab.Protocol == ConnectionProtocol.Cmd;

        foreach (var item in fe.ContextMenu.Items)
        {
            if (item is MenuItem mi)
            {
                if (mi.Name == "TabCtxConnectSftp")
                    mi.Visibility = isSsh && !sftpOpen ? Visibility.Visible : Visibility.Collapsed;
                else if (mi.Name == "TabCtxCloseSftp")
                    mi.Visibility = isSsh && sftpOpen ? Visibility.Visible : Visibility.Collapsed;
                else if (mi.Name == "TabCtxHideCmd")
                    mi.Visibility = isCmd && !tab.IsHiddenInBackground ? Visibility.Visible : Visibility.Collapsed;
            }
            else if (item is Separator sep && sep.Name == "TabCtxSftpSep")
            {
                sep.Visibility = isSsh || isCmd ? Visibility.Visible : Visibility.Collapsed;
            }
        }
    }

    private void TabCtxHideInBackground_Click(object sender, RoutedEventArgs e)
    {
        var tab = GetTabFromMenuItem(sender);
        if (tab == null) return;

        tab.IsHiddenInBackground = true;
        if (_activeTab == tab)
        {
            var nextVisible = _tabs.FirstOrDefault(t => !t.IsHiddenInBackground);
            ActivateTab(nextVisible);
        }
        UpdateHiddenTabsIndicator();
    }

    private void HiddenTabsBtn_Click(object sender, RoutedEventArgs e)
    {
        var hidden = _tabs.Where(t => t.IsHiddenInBackground).ToList();
        if (hidden.Count == 0) return;

        var menu = new ContextMenu();
        foreach (var tab in hidden)
        {
            var mi = new MenuItem
            {
                Header = $"👻 {tab.Title}  ({tab.StatusText})"
            };
            mi.Click += (_, _) =>
            {
                tab.IsHiddenInBackground = false;
                UpdateHiddenTabsIndicator();
                ActivateTab(tab);
            };
            menu.Items.Add(mi);
        }

        if (hidden.Count > 1)
        {
            menu.Items.Add(new Separator());
            var showAll = new MenuItem { Header = "Mostrar todas las pestañas ocultas", FontWeight = FontWeights.SemiBold };
            showAll.Click += (_, _) =>
            {
                foreach (var t in hidden) t.IsHiddenInBackground = false;
                UpdateHiddenTabsIndicator();
                ActivateTab(hidden[0]);
            };
            menu.Items.Add(showAll);
        }

        menu.PlacementTarget = HiddenTabsBtn;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private void UpdateHiddenTabsIndicator()
    {
        int count = _tabs.Count(t => t.IsHiddenInBackground);
        HiddenTabsBtn.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
        HiddenTabsBtn.Content = count == 1 ? "👻 1 en 2° plano" : $"👻 {count} en 2° plano";
    }

    private async void TabCtxConnectSftp_Click(object sender, RoutedEventArgs e)
    {
        var tab = GetTabFromMenuItem(sender);
        if (tab?.View is SshTerminalControl ssh)
        {
            ActivateTab(tab);
            await ssh.OpenSftpAsync();
        }
    }

    private void TabCtxCloseSftp_Click(object sender, RoutedEventArgs e)
    {
        var tab = GetTabFromMenuItem(sender);
        if (tab?.View is SshTerminalControl ssh)
        {
            ssh.CloseSftp();
        }
    }

    private async void TabCtxReconnect_Click(object sender, RoutedEventArgs e)
    {
        var tab = GetTabFromMenuItem(sender);
        if (tab == null) return;

        var configuredEntry = _workspace.Connections.FirstOrDefault(c => c.Id == tab.Connection.Id) ?? tab.Connection;
        if (!TryResolveSessionCredentials(configuredEntry, out var sessionEntry, out var password, out _))
            return;

        tab.Connection = sessionEntry;
        tab.Title = sessionEntry.Name;
        ActivateTab(tab);

        if (tab.View is SshTerminalControl ssh)
            await ssh.ReconnectAsync(sessionEntry, password);
        else if (tab.View is RdpSessionControl rdp)
            rdp.Reconnect(sessionEntry, password);
        else if (tab.View is CmdTerminalControl cmd)
            cmd.Reconnect();
    }

    private bool TryResolveSessionCredentials(
        ConnectionEntry entry,
        out ConnectionEntry sessionEntry,
        out string password,
        out string? warning)
    {
        warning = null;
        password = string.Empty;
        sessionEntry = entry;

        if (entry.Protocol != ConnectionProtocol.Cmd &&
            !_protector.TryUnprotect(entry.ProtectedPassword, out password, out var decryptWarning))
        {
            warning = decryptWarning;
        }

        if (entry.Protocol is ConnectionProtocol.Ssh or ConnectionProtocol.Rdp &&
            (string.IsNullOrWhiteSpace(entry.Username) || string.IsNullOrEmpty(password)))
        {
            _guakeController.SetSuppressBlurHide(true);
            try
            {
                var prompt = new CredentialsPromptDialog(entry, password) { Owner = this };
                if (prompt.ShowDialog() != true)
                    return false;

                password = prompt.EnteredPassword;
                if (prompt.SaveToProfile)
                {
                    entry.Username = prompt.EnteredUsername;
                    entry.ProtectedPassword = string.IsNullOrEmpty(password) ? null : _protector.Protect(password);
                    entry.UpdatedAt = DateTimeOffset.UtcNow;
                    _store.SaveWorkspace(_workspace);
                    RebuildTree();
                }
                else
                {
                    sessionEntry = new ConnectionEntry
                    {
                        Id = entry.Id,
                        Name = entry.Name,
                        FolderId = entry.FolderId,
                        Protocol = entry.Protocol,
                        Host = entry.Host,
                        Port = entry.Port,
                        Username = prompt.EnteredUsername,
                        Domain = entry.Domain,
                        SshVersion = entry.SshVersion,
                        AccentColor = entry.AccentColor,
                        Notes = entry.Notes,
                        RdpSmartSizing = entry.RdpSmartSizing,
                        RdpRedirectClipboard = entry.RdpRedirectClipboard,
                        RdpIgnoreCertWarnings = entry.RdpIgnoreCertWarnings
                    };
                }
            }
            finally
            {
                _guakeController.SetSuppressBlurHide(false);
            }
        }

        return true;
    }

    private void TabCtxDuplicate_Click(object sender, RoutedEventArgs e)
    {
        var tab = GetTabFromMenuItem(sender);
        if (tab != null)
            OpenConnection(tab.Connection, forceNewInstance: true);
    }

    private void TabCtxClose_Click(object sender, RoutedEventArgs e)
    {
        var tab = GetTabFromMenuItem(sender);
        if (tab != null)
            CloseTab(tab);
    }

    // ---- Context Menu Actions ----

    private void CtxNewSshInFolder_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: FolderNodeVm f })
            OpenNewConnectionDialog(ConnectionProtocol.Ssh, f.Id);
    }

    private void CtxNewRdpInFolder_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: FolderNodeVm f })
            OpenNewConnectionDialog(ConnectionProtocol.Rdp, f.Id);
    }

    private void CtxNewCmdInFolder_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: FolderNodeVm f })
            OpenNewConnectionDialog(ConnectionProtocol.Cmd, f.Id);
    }

    private void CtxNewSubfolder_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: FolderNodeVm f })
            OpenNewFolderDialog(f.Id);
    }

    private void CtxEditFolder_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: FolderNodeVm f })
            OpenEditFolderDialog(f.Folder);
    }

    private void CtxDeleteFolder_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: FolderNodeVm f })
            DeleteFolder(f.Folder);
    }

    private void CtxConnect_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: ConnectionNodeVm c })
            OpenConnection(c.Entry, forceNewInstance: false);
    }

    private void CtxConnectNewInstance_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: ConnectionNodeVm c })
            OpenConnection(c.Entry, forceNewInstance: true);
    }

    private void CtxEditConnection_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: ConnectionNodeVm c })
            OpenEditConnectionDialog(c.Entry);
    }

    private void CtxDuplicateConnection_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: ConnectionNodeVm c })
        {
            var src = c.Entry;
            var copy = new ConnectionEntry
            {
                Name = $"{src.Name} (copia)",
                FolderId = src.FolderId,
                Protocol = src.Protocol,
                Host = src.Host,
                Port = src.Port,
                Username = src.Username,
                Domain = src.Domain,
                ProtectedPassword = src.ProtectedPassword,
                SshVersion = src.SshVersion,
                AccentColor = src.AccentColor,
                Notes = src.Notes,
                CmdWorkingDirectory = src.CmdWorkingDirectory,
                CmdStartupCommands = src.CmdStartupCommands,
                RdpSmartSizing = src.RdpSmartSizing,
                RdpRedirectClipboard = src.RdpRedirectClipboard,
                RdpIgnoreCertWarnings = src.RdpIgnoreCertWarnings,
                SortOrder = _workspace.Connections.Count
            };
            _workspace.Connections.Add(copy);
            _store.SaveWorkspace(_workspace);
            RebuildTree();
        }
    }

    private void CtxDeleteConnection_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: ConnectionNodeVm c })
            DeleteConnection(c.Entry);
    }
}
