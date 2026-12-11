using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Snow.Calendar.Desktop.Interop;
using Snow.Calendar.Desktop.Models;
using Snow.Calendar.Desktop.Services;
using Windows.Graphics;
using WinRT.Interop;

namespace Snow.Calendar.Desktop;

/// <summary>
/// 独立轻量设置窗口，承载桌面端视图与外观偏好配置。
/// </summary>
public sealed partial class SettingsWindow : Window
{
    private const double WindowWidthDip = 480;
    private const double WindowHeightDip = 496;

    private static readonly WeekStartDay[] WeekStartOptions =
    [
        WeekStartDay.Monday,
        WeekStartDay.Sunday
    ];

    private static readonly AppThemeMode[] ThemeModeOptions =
    [
        AppThemeMode.System,
        AppThemeMode.Light,
        AppThemeMode.Dark
    ];

    private readonly SettingsService _settingsService;
    private readonly IntPtr _hwnd;
    private bool _isSyncingUi;
    private bool _isClosed;

    public SettingsWindow(SettingsService settingsService)
    {
        _settingsService = settingsService;
        InitializeComponent();

        _hwnd = WindowNative.GetWindowHandle(this);
        ConfigureWindow();
        SyncUiFromSettings(_settingsService.Current);

        _settingsService.SettingsChanged += OnSettingsChanged;
        Closed += OnWindowClosed;
    }

    public void BringToFront()
    {
        if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
        {
            presenter.Restore();
        }

        Activate();
        NativeMethods.SetForegroundWindow(_hwnd);
    }

    private void ConfigureWindow()
    {
        Title = "设置 - Snow.Calendar";
        SystemBackdrop = new MicaBackdrop();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        string iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "CalendarTray.ico");
        if (File.Exists(iconPath))
        {
            AppWindow.SetIcon(iconPath);
        }

        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = true;
        }

        CenterOnCurrentMonitor();
    }

    private void CenterOnCurrentMonitor()
    {
        if (!MonitorPlacementHelper.TryGetMonitorMetrics(
                _hwnd,
                preferCursorMonitor: true,
                out NativeMethods.RECT workArea,
                out double scale))
        {
            return;
        }

        int widthPx = (int)Math.Round(WindowWidthDip * scale);
        int heightPx = (int)Math.Round(WindowHeightDip * scale);

        int workWidth = workArea.Right - workArea.Left;
        int workHeight = workArea.Bottom - workArea.Top;
        int x = workArea.Left + Math.Max(0, (workWidth - widthPx) / 2);
        int y = workArea.Top + Math.Max(0, (workHeight - heightPx) / 2);

        AppWindow.MoveAndResize(new RectInt32(x, y, widthPx, heightPx));
    }

    private void OnSettingsChanged(AppSettings updatedSettings)
    {
        if (_isClosed)
        {
            return;
        }

        DispatcherQueue.TryEnqueue(() =>
        {
            if (_isClosed)
            {
                return;
            }

            SyncUiFromSettings(updatedSettings);
        });
    }

    private void SyncUiFromSettings(AppSettings settings)
    {
        _isSyncingUi = true;
        try
        {
            RootGrid.RequestedTheme = settings.ToElementTheme();
            AppWindow.TitleBar.PreferredTheme = settings.ThemeMode switch
            {
                AppThemeMode.Light => TitleBarTheme.Light,
                AppThemeMode.Dark => TitleBarTheme.Dark,
                _ => TitleBarTheme.UseDefaultAppMode
            };

            FirstDayOfWeekComboBox.SelectedIndex = Math.Max(0, Array.IndexOf(WeekStartOptions, settings.FirstDayOfWeek));
            ShowAdjacentMonthDaysToggle.IsOn = settings.ShowAdjacentMonthDays;
            ShowWeekNumbersToggle.IsOn = settings.ShowWeekNumbers;
            ThemeModeComboBox.SelectedIndex = Math.Max(0, Array.IndexOf(ThemeModeOptions, settings.ThemeMode));

            ResetButton.IsEnabled = !settings.IsDefault();
        }
        finally
        {
            _isSyncingUi = false;
        }
    }

    private void OnFirstDayOfWeekSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        int index = FirstDayOfWeekComboBox.SelectedIndex;
        if (_isSyncingUi || index < 0 || index >= WeekStartOptions.Length)
        {
            return;
        }

        WeekStartDay weekStartDay = WeekStartOptions[index];
        _settingsService.Update(s => s.FirstDayOfWeek = weekStartDay);
    }

    private void OnShowAdjacentMonthDaysToggled(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi)
        {
            return;
        }

        bool isOn = ShowAdjacentMonthDaysToggle.IsOn;
        _settingsService.Update(s => s.ShowAdjacentMonthDays = isOn);
    }

    private void OnShowWeekNumbersToggled(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi)
        {
            return;
        }

        bool isOn = ShowWeekNumbersToggle.IsOn;
        _settingsService.Update(s => s.ShowWeekNumbers = isOn);
    }

    private void OnThemeModeSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        int index = ThemeModeComboBox.SelectedIndex;
        if (_isSyncingUi || index < 0 || index >= ThemeModeOptions.Length)
        {
            return;
        }

        AppThemeMode themeMode = ThemeModeOptions[index];
        _settingsService.Update(s => s.ThemeMode = themeMode);
    }

    private void OnResetButtonClick(object sender, RoutedEventArgs e)
    {
        _settingsService.ResetToDefaults();
    }

    private void OnWindowClosed(object sender, WindowEventArgs args)
    {
        _isClosed = true;
        _settingsService.SettingsChanged -= OnSettingsChanged;
        Closed -= OnWindowClosed;
    }
}
