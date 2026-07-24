using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using PortFlow.Models;
using PortFlow.Services;
using Application = System.Windows.Application;
using Button = System.Windows.Controls.Button;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;
using MessageBox = System.Windows.MessageBox;

namespace PortFlow;

public partial class MainWindow : Window, INotifyPropertyChanged
{
    private const int WmDeviceChange = 0x0219;
    private const int DbtDeviceArrival = 0x8000;
    private const int DbtDeviceRemoveComplete = 0x8004;
    private const int DbtDevNodesChanged = 0x0007;

    private readonly UsbDeviceService _deviceService = new();
    private readonly UsbStorageService _storageService = new();
    private readonly DevicePreferencesStore _preferences = new();
    private readonly DeviceHistoryStore _history = new();
    private readonly StartupService _startup = new();
    private readonly DispatcherTimer _refreshTimer;
    private readonly HashSet<string> _knownConnected = new(StringComparer.OrdinalIgnoreCase);
    private readonly bool _startInBackground = Environment.GetCommandLineArgs()
        .Any(argument => argument.Equals("--background", StringComparison.OrdinalIgnoreCase));
    private List<UsbDevice> _allDevices = [];
    private string _activeFilter = "All";
    private bool _isBusy;
    private bool _isConfigOpen;
    private UsbDevice? _selectedDevice;
    private DeviceEditSnapshot? _editSnapshot;
    private string _statusLine = "Starting device monitor…";
    private string _pageTitle = "USB devices";
    private string _pageSubtitle = "Everything currently connected to this PC";
    private Forms.NotifyIcon? _notifyIcon;
    private Forms.ToolStripMenuItem? _startupMenuItem;
    private bool _startWithWindows;
    private bool _isExiting;
    private bool _trayHintShown;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = this;
        _preferences.Load();
        _history.Load();
        _startWithWindows = _startup.IsEnabled;

        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        _refreshTimer.Tick += async (_, _) =>
        {
            _refreshTimer.Stop();
            await RefreshDevicesAsync(detectNew: true);
        };

        SourceInitialized += OnSourceInitialized;
        Loaded += async (_, _) =>
        {
            await RefreshDevicesAsync(detectNew: false);
            if (_startInBackground)
                Hide();
        };
        Closing += MainWindow_Closing;
        Closed += (_, _) => DisposeTrayIcon();
        Application.Current.SessionEnding += (_, _) => _isExiting = true;
    }

    public ObservableCollection<UsbDevice> VisibleDevices { get; } = [];
    public ObservableCollection<UsbDevice> NewDevices { get; } = [];
    public IReadOnlyList<string> Categories => DeviceCategorizer.Categories;

    public int TotalCount => _allDevices.Count;
    public int NewCount => NewDevices.Count;
    public int TrustedCount => _allDevices.Count(device => device.IsTrusted);
    public bool HasNewDevices => NewCount > 0;
    public bool IsEmpty => VisibleDevices.Count == 0;
    public bool IsNotBusy => !_isBusy;
    public string VisibleCountText => $"{VisibleDevices.Count} device{(VisibleDevices.Count == 1 ? string.Empty : "s")} shown";

    public bool StartWithWindows
    {
        get => _startWithWindows;
        set
        {
            if (_startWithWindows == value)
                return;

            try
            {
                _startup.SetEnabled(value);
                _startWithWindows = value;
                if (_startupMenuItem is not null)
                    _startupMenuItem.Checked = value;
                OnPropertyChanged();
                StatusLine = value
                    ? "PortFlow will start quietly with Windows"
                    : "Windows startup disabled";
            }
            catch (Exception exception)
            {
                MessageBox.Show(
                    this,
                    $"The startup setting could not be changed.\n\n{exception.Message}",
                    "Startup setting",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                OnPropertyChanged();
            }
        }
    }

    public string StatusLine
    {
        get => _statusLine;
        private set { _statusLine = value; OnPropertyChanged(); }
    }

    public string PageTitle
    {
        get => _pageTitle;
        private set { _pageTitle = value; OnPropertyChanged(); }
    }

    public string PageSubtitle
    {
        get => _pageSubtitle;
        private set { _pageSubtitle = value; OnPropertyChanged(); }
    }

    public bool IsConfigOpen
    {
        get => _isConfigOpen;
        private set { _isConfigOpen = value; OnPropertyChanged(); }
    }

    public UsbDevice? SelectedDevice
    {
        get => _selectedDevice;
        private set { _selectedDevice = value; OnPropertyChanged(); }
    }

    private async Task RefreshDevicesAsync(bool detectNew)
    {
        if (_isBusy)
            return;

        _isBusy = true;
        OnPropertyChanged(nameof(IsNotBusy));
        StatusLine = "Reading Windows device information…";

        try
        {
            var scan = await Task.Run(() =>
            {
                var devices = _deviceService.EnumeratePresentDevices().ToList();
                var volumes = _storageService.EnumerateUsbVolumes();
                _storageService.AssignVolumes(devices, volumes);
                return devices;
            });
            var oldById = _allDevices.ToDictionary(device => device.InstanceId, StringComparer.OrdinalIgnoreCase);
            var refreshed = new List<UsbDevice>();
            var arrivals = new List<UsbDevice>();

            foreach (var device in scan)
            {
                _preferences.Apply(device);

                if (oldById.TryGetValue(device.InstanceId, out var existing))
                {
                    device.ConnectedAt = existing.ConnectedAt;
                    device.IsNew = existing.IsNew;
                }
                else
                {
                    device.ConnectedAt = DateTime.Now;
                    device.IsNew = detectNew && !_knownConnected.Contains(device.InstanceId);
                    if (device.IsNew)
                        arrivals.Add(device);
                }

                refreshed.Add(device);
            }

            var removed = detectNew
                ? oldById.Values.Where(device =>
                    refreshed.All(current => !current.InstanceId.Equals(
                        device.InstanceId, StringComparison.OrdinalIgnoreCase))).ToList()
                : [];

            _allDevices = refreshed;
            _history.UpdateSnapshot(refreshed);
            _knownConnected.Clear();
            foreach (var id in refreshed.Select(device => device.InstanceId))
                _knownConnected.Add(id);

            RebuildViews();
            StatusLine = $"Watching for changes • refreshed {DateTime.Now:t}";

            if (arrivals.Count > 0)
            {
                var names = string.Join(", ", arrivals.Take(3).Select(device => device.DisplayName));
                if (arrivals.Count > 3)
                    names += $" and {arrivals.Count - 3} more";
                ShowBalloon("USB device connected", names, Forms.ToolTipIcon.Info);
            }
            else if (removed.Count > 0)
            {
                var names = string.Join(", ", removed.Take(2).Select(device => device.DisplayName));
                ShowBalloon("USB device disconnected", names, Forms.ToolTipIcon.Info);
            }
        }
        catch (Exception exception)
        {
            StatusLine = "Device scan failed";
            MessageBox.Show(
                $"PortFlow could not read Windows device information.\n\n{exception.Message}",
                "Unable to scan USB devices",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        finally
        {
            _isBusy = false;
            OnPropertyChanged(nameof(IsNotBusy));
        }
    }

    private void RebuildViews()
    {
        NewDevices.Clear();
        foreach (var device in _allDevices.Where(device => device.IsNew))
            NewDevices.Add(device);

        var search = SearchBox.Text.Trim();
        IEnumerable<UsbDevice> filtered = _allDevices;

        if (_activeFilter == "New")
            filtered = filtered.Where(device => device.IsNew);
        else if (_activeFilter != "All")
            filtered = filtered.Where(device =>
                device.Category.Equals(_activeFilter, StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(search))
        {
            filtered = filtered.Where(device =>
                Contains(device.DisplayName, search)
                || Contains(device.Name, search)
                || Contains(device.Manufacturer, search)
                || Contains(device.DeviceClass, search)
                || Contains(device.HardwareId, search)
                || Contains(device.Location, search));
        }

        VisibleDevices.Clear();
        foreach (var device in filtered.OrderByDescending(device => device.IsNew).ThenBy(device => device.DisplayName))
            VisibleDevices.Add(device);

        OnPropertyChanged(nameof(TotalCount));
        OnPropertyChanged(nameof(NewCount));
        OnPropertyChanged(nameof(TrustedCount));
        OnPropertyChanged(nameof(HasNewDevices));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(VisibleCountText));
    }

    private static bool Contains(string source, string value) =>
        source.Contains(value, StringComparison.OrdinalIgnoreCase);

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        if (PresentationSource.FromVisual(this) is HwndSource source)
            source.AddHook(WindowMessageHook);
        CreateTrayIcon();
    }

    private IntPtr WindowMessageHook(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == WmDeviceChange && wParam.ToInt32() is
            DbtDeviceArrival or DbtDeviceRemoveComplete or DbtDevNodesChanged)
        {
            _refreshTimer.Stop();
            _refreshTimer.Start();
        }

        return IntPtr.Zero;
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) =>
        await RefreshDevicesAsync(detectNew: true);

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (IsLoaded)
            RebuildViews();
    }

    private void CategoryFilter_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string filter })
            return;

        _activeFilter = filter;
        PageTitle = filter switch
        {
            "All" => "USB devices",
            "New" => "Newly connected",
            _ => filter
        };
        PageSubtitle = filter switch
        {
            "All" => "Everything currently connected to this PC",
            "New" => "Devices waiting for your review",
            _ => $"Connected devices categorized as {filter.ToLowerInvariant()}"
        };
        RebuildViews();
    }

    private void Configure_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: UsbDevice device })
            return;

        SelectedDevice = device;
        _editSnapshot = new DeviceEditSnapshot(device.Alias, device.Category, device.Notes, device.IsTrusted);
        IsConfigOpen = true;
    }

    private void Dismiss_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: UsbDevice device })
        {
            device.IsNew = false;
            RebuildViews();
        }
    }

    private void DismissAll_Click(object sender, RoutedEventArgs e)
    {
        foreach (var device in _allDevices)
            device.IsNew = false;
        RebuildViews();
    }

    private void SaveConfiguration_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedDevice is null)
            return;

        _preferences.Save(SelectedDevice);
        _history.UpdateDeviceLabel(SelectedDevice);
        SelectedDevice.IsNew = false;
        IsConfigOpen = false;
        _editSnapshot = null;
        RebuildViews();
        StatusLine = $"Saved settings for {SelectedDevice.DisplayName}";
    }

    private void CancelConfiguration_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedDevice is not null && _editSnapshot is not null)
        {
            SelectedDevice.Alias = _editSnapshot.Alias;
            SelectedDevice.Category = _editSnapshot.Category;
            SelectedDevice.Notes = _editSnapshot.Notes;
            SelectedDevice.IsTrusted = _editSnapshot.IsTrusted;
        }

        IsConfigOpen = false;
        SelectedDevice = null;
        _editSnapshot = null;
        RebuildViews();
    }

    private void OpenDeviceManager_Click(object sender, RoutedEventArgs e) =>
        OpenWithShell("devmgmt.msc");

    private void OpenHistory_Click(object sender, RoutedEventArgs e)
    {
        var historyWindow = new HistoryWindow(_history) { Owner = this };
        historyWindow.ShowDialog();
    }

    private void OpenVolume_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: UsbDevice { Volume: not null } device })
            OpenWithShell(device.Volume.RootPath);
    }

    private async void EjectVolume_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: UsbDevice { Volume: not null } device })
            return;

        var answer = MessageBox.Show(
            this,
            $"Safely eject {device.DisplayName} ({device.Volume.RootPath})?\n\n" +
            "Close files and applications using this drive first.",
            "Safely eject USB device",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes)
            return;

        var result = await Task.Run(() => _deviceService.RequestSafeEject(device.InstanceId));
        if (result.Success)
        {
            StatusLine = result.Message;
            ShowBalloon("Safe to remove hardware", device.DisplayName, Forms.ToolTipIcon.Info);
            _refreshTimer.Stop();
            _refreshTimer.Start();
        }
        else
        {
            MessageBox.Show(
                this,
                $"{result.Message}\n\nTry closing open files, or use Windows' Safely Remove Hardware menu.",
                "The device could not be ejected",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }

    private void OpenDeviceProperties_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: UsbDevice device })
            return;

        try
        {
            var startInfo = new ProcessStartInfo("rundll32.exe")
            {
                UseShellExecute = true
            };
            startInfo.ArgumentList.Add("devmgr.dll,DeviceProperties_RunDLL");
            startInfo.ArgumentList.Add("/DeviceID");
            startInfo.ArgumentList.Add(device.InstanceId);
            Process.Start(startInfo);
        }
        catch
        {
            OpenWithShell("devmgmt.msc");
        }
    }

    private static void OpenWithShell(string target)
    {
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                $"Windows could not open the requested item.\n\n{exception.Message}",
                "Unable to open item",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }

    private void CreateTrayIcon()
    {
        if (_notifyIcon is not null)
            return;

        var menu = new Forms.ContextMenuStrip();
        var openItem = new Forms.ToolStripMenuItem("Open PortFlow");
        openItem.Click += (_, _) => Dispatcher.Invoke(ShowFromTray);
        var scanItem = new Forms.ToolStripMenuItem("Scan USB devices now");
        scanItem.Click += async (_, _) => await Dispatcher.InvokeAsync(
            async () => await RefreshDevicesAsync(detectNew: true));
        _startupMenuItem = new Forms.ToolStripMenuItem("Start with Windows")
        {
            CheckOnClick = true,
            Checked = _startWithWindows
        };
        _startupMenuItem.CheckedChanged += (_, _) =>
            Dispatcher.Invoke(() => StartWithWindows = _startupMenuItem.Checked);
        var exitItem = new Forms.ToolStripMenuItem("Exit");
        exitItem.Click += (_, _) => Dispatcher.Invoke(ExitApplication);

        menu.Items.Add(openItem);
        menu.Items.Add(scanItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(_startupMenuItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(exitItem);

        _notifyIcon = new Forms.NotifyIcon
        {
            Icon = Drawing.SystemIcons.Information,
            Text = "PortFlow — USB monitor",
            ContextMenuStrip = menu,
            Visible = true
        };
        _notifyIcon.DoubleClick += (_, _) => Dispatcher.Invoke(ShowFromTray);
        _notifyIcon.BalloonTipClicked += (_, _) => Dispatcher.Invoke(ShowFromTray);
    }

    private void MainWindow_Closing(object? sender, CancelEventArgs e)
    {
        if (_isExiting)
            return;

        e.Cancel = true;
        Hide();
        if (!_trayHintShown)
        {
            _trayHintShown = true;
            ShowBalloon(
                "PortFlow is still monitoring",
                "Double-click the tray icon to reopen it, or choose Exit from its menu.",
                Forms.ToolTipIcon.Info);
        }
    }

    private void ShowFromTray()
    {
        Show();
        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;
        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
    }

    private void ExitApplication()
    {
        _isExiting = true;
        DisposeTrayIcon();
        Close();
        Application.Current.Shutdown();
    }

    private void ShowBalloon(string title, string message, Forms.ToolTipIcon icon)
    {
        if (_notifyIcon is null)
            return;

        _notifyIcon.BalloonTipTitle = title;
        _notifyIcon.BalloonTipText = message;
        _notifyIcon.BalloonTipIcon = icon;
        _notifyIcon.ShowBalloonTip(4500);
    }

    private void DisposeTrayIcon()
    {
        if (_notifyIcon is null)
            return;

        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _notifyIcon = null;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    private sealed record DeviceEditSnapshot(string Alias, string Category, string Notes, bool IsTrusted);
}
