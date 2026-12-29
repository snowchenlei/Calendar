using Microsoft.UI.Xaml;
using Snow.Calendar.Common;
using Snow.Calendar.Common.Service;
using Snow.Calendar.Desktop.Services;

namespace Snow.Calendar.Desktop;

public partial class App : Application
{
    private SettingsService? _settingsService;
    private CustomHolidayService? _customHolidayService;
    private StartupService? _startupService;
    private UpdateService? _updateService;
    private HolidaySyncService? _holidaySyncService;
    private CancellationTokenSource? _startupUpdateCts;
    private CancellationTokenSource? _startupHolidaySyncCts;
    private OfflineResource? _resource;
    private MainWindow? _mainWindow;
    private DesktopWidgetWindow? _desktopWidgetWindow;
    private SettingsWindow? _settingsWindow;
    private TrayIconService? _trayIconService;

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _settingsService = new SettingsService();
        _customHolidayService = new CustomHolidayService();
        _startupService = new StartupService();
        _startupService.SyncExecutablePathIfEnabled();
        UpdateService.CleanupDownloadedUpdates();
        _updateService = new UpdateService();

        OfflineResource resource = new(_updateService.CurrentVersion);
        _resource = resource;
        _holidaySyncService = new HolidaySyncService(resource, _updateService.CurrentVersion);
        IDayHelper dayHelper = new DayHelper();
        IHolidayHelper holidayHelper = new HolidayHelper(resource, dayHelper);
        Constellation constellation = new Constellation();
        ICalendarService calendarService = new CalendarService(holidayHelper, constellation);
        CalendarGridService gridService = new CalendarGridService(calendarService, holidayHelper, _customHolidayService);

        _mainWindow = new MainWindow(gridService, _settingsService, _customHolidayService, resource);
        _mainWindow.SettingsRequested += OpenSettingsWindow;

        _desktopWidgetWindow = new DesktopWidgetWindow(gridService, _settingsService, _customHolidayService, resource);

        _trayIconService = new TrayIconService();
        _trayIconService.GetDesktopWidgetState = () =>
        {
            Models.AppSettings current = _settingsService.Current;
            return (current.DesktopWidgetEnabled, current.DesktopWidgetLocked, current.DesktopWidgetAlwaysOnTop, current.DesktopWidgetClickThrough);
        };
        _trayIconService.GetHasAvailableUpdate = () => _updateService?.HasAvailableUpdate == true;
        _trayIconService.LeftClicked += () => _mainWindow.DispatcherQueue.TryEnqueue(_mainWindow.ToggleFlyout);
        _trayIconService.ToggleRequested += () => _mainWindow.DispatcherQueue.TryEnqueue(_mainWindow.ToggleFlyout);
        _trayIconService.ShowRequested += () => _mainWindow.DispatcherQueue.TryEnqueue(_mainWindow.ShowFlyout);
        _trayIconService.ToggleDesktopWidgetRequested += () =>
            _mainWindow.DispatcherQueue.TryEnqueue(() => _settingsService.Update(s => s.DesktopWidgetEnabled = !s.DesktopWidgetEnabled));
        _trayIconService.ToggleDesktopWidgetLockRequested += () =>
            _mainWindow.DispatcherQueue.TryEnqueue(() => _settingsService.Update(s => s.DesktopWidgetLocked = !s.DesktopWidgetLocked));
        _trayIconService.ToggleDesktopWidgetAlwaysOnTopRequested += () =>
            _mainWindow.DispatcherQueue.TryEnqueue(() => _settingsService.Update(s => s.DesktopWidgetAlwaysOnTop = !s.DesktopWidgetAlwaysOnTop));
        _trayIconService.ToggleDesktopWidgetClickThroughRequested += () =>
            _mainWindow.DispatcherQueue.TryEnqueue(() => _settingsService.Update(s => s.DesktopWidgetClickThrough = !s.DesktopWidgetClickThrough));
        _trayIconService.SettingsRequested += () => _mainWindow.DispatcherQueue.TryEnqueue(OpenSettingsWindow);
        _trayIconService.SystemTimeChanged += () => _mainWindow.DispatcherQueue.TryEnqueue(() =>
        {
            _mainWindow.NotifySystemTimeChanged();
            _desktopWidgetWindow?.NotifySystemTimeChanged();
        });
        _trayIconService.ExitRequested += () => _mainWindow.DispatcherQueue.TryEnqueue(ExitApplication);
        _trayIconService.Initialize();

        if (_settingsService.Current.AutoCheckUpdates)
        {
            ScheduleStartupUpdateCheck();
        }

        if (_settingsService.Current.AutoSyncHolidays)
        {
            ScheduleStartupHolidaySync();
        }
    }

    private void ScheduleStartupHolidaySync()
    {
        HolidaySyncService? syncService = _holidaySyncService;
        if (syncService is null)
        {
            return;
        }

        _startupHolidaySyncCts?.Cancel();
        _startupHolidaySyncCts?.Dispose();
        _startupHolidaySyncCts = new CancellationTokenSource();
        CancellationToken token = _startupHolidaySyncCts.Token;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(3), token).ConfigureAwait(false);
                await syncService.SyncAsync(token).ConfigureAwait(false);
            }
            catch
            {
                // 启动后台同步节日数据失败时静默忽略，继续使用本地配置。
            }
        }, token);
    }

    private void ScheduleStartupUpdateCheck()
    {
        UpdateService? updateService = _updateService;
        if (updateService is null)
        {
            return;
        }

        _startupUpdateCts?.Cancel();
        _startupUpdateCts?.Dispose();
        _startupUpdateCts = new CancellationTokenSource();
        CancellationToken token = _startupUpdateCts.Token;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(3), token).ConfigureAwait(false);
                await updateService.CheckForUpdatesAsync(token).ConfigureAwait(false);
            }
            catch
            {
                // 启动后台检查更新失败时静默忽略，不打断本地离线使用体验。
            }
        }, token);
    }

    private void OpenSettingsWindow()
    {
        if (_settingsService is null || _customHolidayService is null || _startupService is null || _updateService is null || _holidaySyncService is null || _resource is null)
        {
            return;
        }

        if (_settingsWindow is not null)
        {
            _settingsWindow.BringToFront();
            return;
        }

        SettingsWindow window = new(_settingsService, _customHolidayService, _startupService, _updateService, _holidaySyncService, _resource, ExitApplication);
        window.Closed += OnSettingsWindowClosed;
        _settingsWindow = window;
        window.BringToFront();
    }

    private void OnSettingsWindowClosed(object sender, WindowEventArgs args)
    {
        if (sender is SettingsWindow window)
        {
            window.Closed -= OnSettingsWindowClosed;
        }

        if (ReferenceEquals(_settingsWindow, sender))
        {
            _settingsWindow = null;
        }
    }

    private void ExitApplication()
    {
        _startupUpdateCts?.Cancel();
        _startupUpdateCts?.Dispose();
        _startupUpdateCts = null;

        _startupHolidaySyncCts?.Cancel();
        _startupHolidaySyncCts?.Dispose();
        _startupHolidaySyncCts = null;

        _holidaySyncService?.Dispose();
        _holidaySyncService = null;

        _updateService?.Dispose();
        _updateService = null;

        _trayIconService?.Dispose();
        _trayIconService = null;

        if (_settingsWindow is not null)
        {
            SettingsWindow settingsWindow = _settingsWindow;
            _settingsWindow = null;
            settingsWindow.Closed -= OnSettingsWindowClosed;
            settingsWindow.Close();
        }

        if (_desktopWidgetWindow is not null)
        {
            _desktopWidgetWindow.ForceClose();
            _desktopWidgetWindow = null;
        }

        if (_mainWindow is not null)
        {
            _mainWindow.SettingsRequested -= OpenSettingsWindow;
            _mainWindow.ForceClose();
            _mainWindow = null;
        }

        Exit();
    }
}
