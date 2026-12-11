using System.Runtime.InteropServices;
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

    private readonly SettingsService _settingsService;
    private readonly IntPtr _hwnd;
    private bool _isSyncingUi;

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
        IntPtr hMonitor = IntPtr.Zero;
        if (NativeMethods.GetCursorPos(out NativeMethods.POINT cursorPt))
        {
            hMonitor = NativeMethods.MonitorFromPoint(cursorPt, NativeMethods.MONITOR_DEFAULTTONEAREST);
        }

        if (hMonitor == IntPtr.Zero)
        {
            hMonitor = NativeMethods.MonitorFromWindow(_hwnd, NativeMethods.MONITOR_DEFAULTTONEAREST);
        }

        var monitorInfo = new NativeMethods.MONITORINFO
        {
            cbSize = (uint)Marshal.SizeOf<NativeMethods.MONITORINFO>()
        };

        if (!NativeMethods.GetMonitorInfoW(hMonitor, ref monitorInfo))
        {
            return;
        }

        uint dpi = NativeMethods.GetDpiForWindow(_hwnd);
        double scale = (dpi == 0 ? 96u : dpi) / 96.0;

        int widthPx = (int)Math.Round(WindowWidthDip * scale);
        int heightPx = (int)Math.Round(WindowHeightDip * scale);

        int workWidth = monitorInfo.rcWork.Right - monitorInfo.rcWork.Left;
        int workHeight = monitorInfo.rcWork.Bottom - monitorInfo.rcWork.Top;
        int x = monitorInfo.rcWork.Left + Math.Max(0, (workWidth - widthPx) / 2);
        int y = monitorInfo.rcWork.Top + Math.Max(0, (workHeight - heightPx) / 2);

        AppWindow.MoveAndResize(new RectInt32(x, y, widthPx, heightPx));
    }

    private void OnSettingsChanged(AppSettings updatedSettings)
    {
        DispatcherQueue.TryEnqueue(() => SyncUiFromSettings(updatedSettings));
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

            FirstDayOfWeekComboBox.SelectedIndex = settings.FirstDayOfWeek == WeekStartDay.Sunday ? 1 : 0;
            ShowAdjacentMonthDaysToggle.IsOn = settings.ShowAdjacentMonthDays;
            ShowWeekNumbersToggle.IsOn = settings.ShowWeekNumbers;
            ThemeModeComboBox.SelectedIndex = settings.ThemeMode switch
            {
                AppThemeMode.Light => 1,
                AppThemeMode.Dark => 2,
                _ => 0
            };

            ResetButton.IsEnabled = !settings.IsDefault();
        }
        finally
        {
            _isSyncingUi = false;
        }
    }

    private void OnFirstDayOfWeekSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isSyncingUi || FirstDayOfWeekComboBox.SelectedItem is not ComboBoxItem { Tag: string tag })
        {
            return;
        }

        WeekStartDay weekStartDay = string.Equals(tag, nameof(WeekStartDay.Sunday), StringComparison.Ordinal)
            ? WeekStartDay.Sunday
            : WeekStartDay.Monday;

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
        if (_isSyncingUi || ThemeModeComboBox.SelectedItem is not ComboBoxItem { Tag: string tag })
        {
            return;
        }

        AppThemeMode themeMode = tag switch
        {
            nameof(AppThemeMode.Light) => AppThemeMode.Light,
            nameof(AppThemeMode.Dark) => AppThemeMode.Dark,
            _ => AppThemeMode.System
        };

        _settingsService.Update(s => s.ThemeMode = themeMode);
    }

    private void OnResetButtonClick(object sender, RoutedEventArgs e)
    {
        _settingsService.ResetToDefaults();
    }

    private void OnWindowClosed(object sender, WindowEventArgs args)
    {
        _settingsService.SettingsChanged -= OnSettingsChanged;
        Closed -= OnWindowClosed;
    }
}
