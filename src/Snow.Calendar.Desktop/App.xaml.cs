using Microsoft.UI.Xaml;
using Snow.Calendar.Common;
using Snow.Calendar.Common.Service;
using Snow.Calendar.Desktop.Services;

namespace Snow.Calendar.Desktop;

public partial class App : Application
{
    private SettingsService? _settingsService;
    private StartupService? _startupService;
    private Resource? _resource;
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
        _startupService = new StartupService();
        _startupService.SyncExecutablePathIfEnabled();

        Resource resource = new OfflineResource();
        _resource = resource;
        IDayHelper dayHelper = new DayHelper();
        IHolidayHelper holidayHelper = new HolidayHelper(resource, dayHelper);
        Constellation constellation = new Constellation();
        ICalendarService calendarService = new CalendarService(holidayHelper, constellation);
        CalendarGridService gridService = new CalendarGridService(calendarService);

        _mainWindow = new MainWindow(gridService, _settingsService);
        _mainWindow.SettingsRequested += OpenSettingsWindow;

        _desktopWidgetWindow = new DesktopWidgetWindow(gridService, _settingsService);

        _trayIconService = new TrayIconService();
        _trayIconService.GetDesktopWidgetState = () =>
        {
            Models.AppSettings current = _settingsService.Current;
            return (current.DesktopWidgetEnabled, current.DesktopWidgetLocked, current.DesktopWidgetAlwaysOnTop, current.DesktopWidgetClickThrough);
        };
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
    }

    private void OpenSettingsWindow()
    {
        if (_settingsService is null || _startupService is null || _resource is null)
        {
            return;
        }

        if (_settingsWindow is not null)
        {
            _settingsWindow.BringToFront();
            return;
        }

        SettingsWindow window = new(_settingsService, _startupService, _resource);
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
