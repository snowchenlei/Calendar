using Microsoft.UI.Xaml;
using Snow.Calendar.Common;
using Snow.Calendar.Common.Service;
using Snow.Calendar.Desktop.Services;

namespace Snow.Calendar.Desktop;

public partial class App : Application
{
    private MainWindow? _mainWindow;
    private TrayIconService? _trayIconService;

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        Resource resource = new OfflineResource();
        IDayHelper dayHelper = new DayHelper();
        IHolidayHelper holidayHelper = new HolidayHelper(resource, dayHelper);
        Constellation constellation = new Constellation();
        ICalendarService calendarService = new CalendarService(holidayHelper, constellation);
        CalendarGridService gridService = new CalendarGridService(calendarService);

        _mainWindow = new MainWindow(gridService);

        _trayIconService = new TrayIconService();
        _trayIconService.LeftClicked += () => _mainWindow.DispatcherQueue.TryEnqueue(_mainWindow.ToggleFlyout);
        _trayIconService.ToggleRequested += () => _mainWindow.DispatcherQueue.TryEnqueue(_mainWindow.ToggleFlyout);
        _trayIconService.ShowRequested += () => _mainWindow.DispatcherQueue.TryEnqueue(_mainWindow.ShowFlyout);
        _trayIconService.SystemTimeChanged += () => _mainWindow.DispatcherQueue.TryEnqueue(_mainWindow.NotifySystemTimeChanged);
        _trayIconService.ExitRequested += () => _mainWindow.DispatcherQueue.TryEnqueue(ExitApplication);
        _trayIconService.Initialize();
    }

    private void ExitApplication()
    {
        _trayIconService?.Dispose();
        _trayIconService = null;

        _mainWindow?.ForceClose();
        _mainWindow = null;

        Exit();
    }
}
