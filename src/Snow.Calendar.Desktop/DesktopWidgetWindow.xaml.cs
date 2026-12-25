using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Snow.Calendar.Desktop.Interop;
using Snow.Calendar.Desktop.Models;
using Snow.Calendar.Desktop.Services;
using Windows.Graphics;
using WinRT.Interop;

namespace Snow.Calendar.Desktop;

/// <summary>
/// 常驻桌面底层的独立日历挂件窗口，支持自由拖拽、位置记忆、锁定、透明度调节与鼠标穿透。
/// </summary>
public sealed partial class DesktopWidgetWindow : Window
{
    private const double BaseWidgetWidthDip = 452;
    private const double WeekNumberColumnExtraWidthDip = 38;
    private const double BaseWidgetHeightDip = 466;
    private const double RowHeightStepDip = 60;
    private const double DefaultTopRightMarginDip = 24;

    private const int MinSupportedYear = 1901;
    private const int MaxSupportedYear = 2100;
    private const int WheelDeltaThreshold = 120;
    private const nuint SubclassId = 0x53435744; // "SCWD"

    private readonly CalendarGridService _gridService;
    private readonly SettingsService _settingsService;
    private readonly CustomHolidayService _customHolidayService;
    private readonly OfflineResource _resource;
    private readonly IntPtr _hwnd;
    private readonly DispatcherQueueTimer _midnightTimer;
    private readonly NativeMethods.SubclassProcDelegate _subclassProc;

    private AppSettings _settings;
    private DateTime _currentToday;
    private int _displayYear;
    private int _displayMonth;
    private DateTime? _selectedDate;

    private IReadOnlyList<CalendarDayCell> _currentCells = [];
    private int _currentRowCount = CalendarGridService.MaxRowCount;
    private int _monthWheelAccumulator;
    private IntPtr _desktopHostHwnd;
    private bool _isSubclassInstalled;
    private bool _allowZOrderChange;
    private bool _isDragging;
    private NativeMethods.POINT _dragStartCursor;
    private PointInt32 _dragStartWindowPos;
    private bool _isExiting;

    public DesktopWidgetWindow(
        CalendarGridService gridService,
        SettingsService settingsService,
        CustomHolidayService customHolidayService,
        OfflineResource resource)
    {
        _gridService = gridService;
        _settingsService = settingsService;
        _customHolidayService = customHolidayService;
        _resource = resource;
        _settings = _settingsService.Current;
        _subclassProc = SubclassWndProc;

        InitializeComponent();

        _hwnd = WindowNative.GetWindowHandle(this);
        ConfigureWidgetWindow();

        _currentToday = DateTime.Today;
        _displayYear = _currentToday.Year;
        _displayMonth = _currentToday.Month;
        _selectedDate = _currentToday;

        ApplySettingsVisuals();
        RefreshCalendarGrid();
        ApplyWindowStylesAndOpacity();
        SyncVisibilityAndPlacement(repositionFromSettings: true);

        _settingsService.SettingsChanged += OnSettingsChanged;
        _customHolidayService.RulesChanged += OnHolidaysUpdated;
        _resource.HolidaysUpdated += OnHolidaysUpdated;

        _midnightTimer = DispatcherQueue.CreateTimer();
        _midnightTimer.IsRepeating = false;
        _midnightTimer.Tick += OnMidnightTimerTick;
        ScheduleNextMidnightCheck();
    }

    public void NotifySystemTimeChanged()
    {
        CheckAndRefreshIfDateChanged();
        ScheduleNextMidnightCheck();
    }

    public void ForceClose()
    {
        _isExiting = true;
        _settingsService.SettingsChanged -= OnSettingsChanged;
        _customHolidayService.RulesChanged -= OnHolidaysUpdated;
        _resource.HolidaysUpdated -= OnHolidaysUpdated;
        _midnightTimer.Stop();

        if (_isSubclassInstalled)
        {
            NativeMethods.RemoveWindowSubclass(_hwnd, _subclassProc, SubclassId);
            _isSubclassInstalled = false;
        }

        Close();
    }

    private void ConfigureWidgetWindow()
    {
        Title = "Snow.Calendar 桌面挂件";
        SystemBackdrop = new AlwaysActiveDesktopAcrylicBackdrop(_hwnd);
        ExtendsContentIntoTitleBar = true;

        AppWindow.IsShownInSwitchers = false;
        AppWindow.Closing += (_, args) =>
        {
            if (!_isExiting)
            {
                args.Cancel = true;
                _settingsService.Update(s => s.DesktopWidgetEnabled = false);
            }
        };

        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
            presenter.SetBorderAndTitleBar(true, false);
        }

        int cornerPreference = NativeMethods.DWMWCP_ROUND;
        NativeMethods.DwmSetWindowAttribute(
            _hwnd,
            NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE,
            ref cornerPreference,
            sizeof(int));

        if (!_settings.DesktopWidgetAlwaysOnTop)
        {
            AttachOwnerToDesktopHost();
        }

        _isSubclassInstalled = NativeMethods.SetWindowSubclass(_hwnd, _subclassProc, SubclassId, 0);

        AppWindow.Hide();
    }

    /// <summary>
    /// 将桌面承载 SHELLDLL_DefView 的窗口设为本窗口的 Owner，使挂件在按 Win+D 显示桌面时保持可见。
    /// </summary>
    private void AttachOwnerToDesktopHost()
    {
        IntPtr desktopHost = FindDesktopHostWindow();
        if (desktopHost != IntPtr.Zero)
        {
            _desktopHostHwnd = desktopHost;
            NativeMethods.SetWindowLongPtr(_hwnd, NativeMethods.GWLP_HWNDPARENT, desktopHost);
        }
    }

    private static IntPtr FindDesktopHostWindow()
    {
        IntPtr progman = NativeMethods.FindWindowW("Progman", null);
        if (progman != IntPtr.Zero
            && NativeMethods.FindWindowExW(progman, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero)
        {
            return progman;
        }

        IntPtr foundHost = IntPtr.Zero;
        NativeMethods.EnumWindows((topHwnd, _) =>
        {
            IntPtr defView = NativeMethods.FindWindowExW(topHwnd, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (defView != IntPtr.Zero)
            {
                foundHost = topHwnd;
                return false;
            }

            return true;
        }, IntPtr.Zero);

        return foundHost != IntPtr.Zero ? foundHost : progman;
    }

    private IntPtr SubclassWndProc(
        IntPtr hWnd,
        uint uMsg,
        IntPtr wParam,
        IntPtr lParam,
        nuint uIdSubclass,
        nuint dwRefData)
    {
        switch (uMsg)
        {
            case NativeMethods.WM_WINDOWPOSCHANGING:
                if (!_allowZOrderChange && lParam != IntPtr.Zero)
                {
                    NativeMethods.WINDOWPOS wp = Marshal.PtrToStructure<NativeMethods.WINDOWPOS>(lParam);
                    wp.flags |= NativeMethods.SWP_NOZORDER;
                    Marshal.StructureToPtr(wp, lParam, false);
                }
                break;

            case NativeMethods.WM_EXITSIZEMOVE:
                SaveCurrentWindowPosition();
                ApplyZOrder();
                break;
        }

        return NativeMethods.DefSubclassProc(hWnd, uMsg, wParam, lParam);
    }

    private void SaveCurrentWindowPosition()
    {
        if (_isExiting || !AppWindow.IsVisible)
        {
            return;
        }

        if (!NativeMethods.GetWindowRect(_hwnd, out NativeMethods.RECT rect))
        {
            return;
        }

        int left = rect.Left;
        int top = rect.Top;

        if (_settings.DesktopWidgetX == left && _settings.DesktopWidgetY == top)
        {
            return;
        }

        _settings.DesktopWidgetX = left;
        _settings.DesktopWidgetY = top;
        _settingsService.Update(s =>
        {
            s.DesktopWidgetX = left;
            s.DesktopWidgetY = top;
        });
    }

    private void ApplyWindowStylesAndOpacity()
    {
        nint exStyle = NativeMethods.GetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE);
        exStyle |= NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_NOACTIVATE;

        if (_settings.DesktopWidgetClickThrough)
        {
            exStyle |= NativeMethods.WS_EX_TRANSPARENT;
        }
        else
        {
            exStyle &= ~NativeMethods.WS_EX_TRANSPARENT;
        }

        NativeMethods.SetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE, exStyle);

        int opacityPercent = Math.Clamp(_settings.DesktopWidgetOpacity, 30, 100);
        byte alpha = (byte)Math.Round(opacityPercent * 255.0 / 100.0);
        NativeMethods.SetLayeredWindowAttributes(_hwnd, 0, alpha, NativeMethods.LWA_ALPHA);

        NativeMethods.SetWindowPos(
            _hwnd,
            IntPtr.Zero,
            0,
            0,
            0,
            0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_FRAMECHANGED);

        ApplyZOrder();
    }

    private void ApplyZOrder()
    {
        if (_settings.DesktopWidgetAlwaysOnTop)
        {
            if (_desktopHostHwnd != IntPtr.Zero)
            {
                _desktopHostHwnd = IntPtr.Zero;
                NativeMethods.SetWindowLongPtr(_hwnd, NativeMethods.GWLP_HWNDPARENT, IntPtr.Zero);
            }

            _allowZOrderChange = true;
            try
            {
                NativeMethods.SetWindowPos(
                    _hwnd,
                    NativeMethods.HWND_TOPMOST,
                    0,
                    0,
                    0,
                    0,
                    NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
            }
            finally
            {
                _allowZOrderChange = false;
            }

            return;
        }

        nint exStyle = NativeMethods.GetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE);
        if ((exStyle & NativeMethods.WS_EX_TOPMOST) != 0)
        {
            _allowZOrderChange = true;
            try
            {
                NativeMethods.SetWindowPos(
                    _hwnd,
                    NativeMethods.HWND_NOTOPMOST,
                    0,
                    0,
                    0,
                    0,
                    NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
            }
            finally
            {
                _allowZOrderChange = false;
            }
        }

        PlaceJustAboveDesktop();
    }

    /// <summary>
    /// 将挂件精准放到桌面宿主窗口（SHELLDLL_DefView 所在层）的紧上方、所有普通窗口的最下方，
    /// 避免被桌面壁纸覆盖，同时不遮挡其他应用窗口。
    /// </summary>
    private void PlaceJustAboveDesktop()
    {
        if (_desktopHostHwnd == IntPtr.Zero || !NativeMethods.IsWindow(_desktopHostHwnd))
        {
            AttachOwnerToDesktopHost();
        }

        IntPtr insertAfter = NativeMethods.HWND_BOTTOM;
        if (_desktopHostHwnd != IntPtr.Zero)
        {
            IntPtr aboveDesktop = NativeMethods.GetWindow(_desktopHostHwnd, NativeMethods.GW_HWNDPREV);
            if (aboveDesktop == _hwnd)
            {
                return;
            }

            if (aboveDesktop != IntPtr.Zero)
            {
                insertAfter = aboveDesktop;
            }
            else
            {
                // 桌面本身已位于最顶层（无其他普通窗口）时，保持在桌面之上即可
                return;
            }
        }

        _allowZOrderChange = true;
        try
        {
            NativeMethods.SetWindowPos(
                _hwnd,
                insertAfter,
                0,
                0,
                0,
                0,
                NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
        }
        finally
        {
            _allowZOrderChange = false;
        }
    }

    private void OnSettingsChanged(AppSettings _)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_isExiting)
            {
                return;
            }

            AppSettings previous = _settings;
            AppSettings updated = _settingsService.Current;
            _settings = updated;

            bool themeChanged = updated.ThemeMode != previous.ThemeMode;
            bool firstDayChanged = updated.FirstDayOfWeek != previous.FirstDayOfWeek;
            bool weekNumbersChanged = updated.ShowWeekNumbers != previous.ShowWeekNumbers;
            bool lockChanged = updated.DesktopWidgetLocked != previous.DesktopWidgetLocked;
            bool alwaysOnTopChanged = updated.DesktopWidgetAlwaysOnTop != previous.DesktopWidgetAlwaysOnTop;
            bool calendarContentChanged = firstDayChanged
                || updated.ShowAdjacentMonthDays != previous.ShowAdjacentMonthDays
                || updated.ShowHolidayAdjustments != previous.ShowHolidayAdjustments
                || updated.WeekendRestBadgeMode != previous.WeekendRestBadgeMode
                || !AreSubtitleItemsEqual(previous.SubtitleItems, updated.SubtitleItems)
                || !AreDisabledHolidaysEqual(previous.DisabledHolidays, updated.DisabledHolidays);
            bool windowStyleOrOpacityChanged = updated.DesktopWidgetClickThrough != previous.DesktopWidgetClickThrough
                || Math.Clamp(updated.DesktopWidgetOpacity, 30, 100) != Math.Clamp(previous.DesktopWidgetOpacity, 30, 100);
            bool enabledChanged = updated.DesktopWidgetEnabled != previous.DesktopWidgetEnabled;
            bool positionChanged = updated.DesktopWidgetX != previous.DesktopWidgetX
                || updated.DesktopWidgetY != previous.DesktopWidgetY;

            if (themeChanged)
            {
                RootGrid.RequestedTheme = _settings.ToElementTheme();
            }

            if (firstDayChanged)
            {
                WeekdayHeaderRepeater.ItemsSource = CalendarGridService.BuildWeekdayHeaders(_settings.FirstDayOfWeek);
            }

            if (weekNumbersChanged)
            {
                Visibility weekVisibility = _settings.ShowWeekNumbers ? Visibility.Visible : Visibility.Collapsed;
                WeekNumberHeaderPanel.Visibility = weekVisibility;
                WeekNumberColumnPanel.Visibility = weekVisibility;
            }

            if (lockChanged)
            {
                ApplyLockVisuals();
            }

            if (alwaysOnTopChanged)
            {
                ApplyPinVisuals();
            }

            if (calendarContentChanged)
            {
                RefreshCalendarGrid();
            }
            else if (weekNumbersChanged && AppWindow.IsVisible)
            {
                UpdateWindowBounds(useSettingsOrDefaultPosition: false);
                ApplyZOrder();
            }

            if (windowStyleOrOpacityChanged)
            {
                ApplyWindowStylesAndOpacity();
            }
            else if (alwaysOnTopChanged)
            {
                ApplyZOrder();
            }

            if (enabledChanged || positionChanged)
            {
                SyncVisibilityAndPlacement(repositionFromSettings: true);
            }
        });
    }

    private void OnHolidaysUpdated()
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_isExiting)
            {
                return;
            }

            RefreshCalendarGrid();
        });
    }

    private void ApplySettingsVisuals()
    {
        RootGrid.RequestedTheme = _settings.ToElementTheme();
        WeekdayHeaderRepeater.ItemsSource = CalendarGridService.BuildWeekdayHeaders(_settings.FirstDayOfWeek);

        Visibility weekVisibility = _settings.ShowWeekNumbers ? Visibility.Visible : Visibility.Collapsed;
        WeekNumberHeaderPanel.Visibility = weekVisibility;
        WeekNumberColumnPanel.Visibility = weekVisibility;

        ApplyLockVisuals();
        ApplyPinVisuals();
    }

    private void ApplyLockVisuals()
    {
        bool isLocked = _settings.DesktopWidgetLocked;
        UnlockedIcon.Visibility = isLocked ? Visibility.Collapsed : Visibility.Visible;
        LockedIcon.Visibility = isLocked ? Visibility.Visible : Visibility.Collapsed;
        ToolTipService.SetToolTip(LockButton, isLocked ? "已固定位置（点击取消固定）" : "拖动标题栏可移动（点击固定位置）");
    }

    private void ApplyPinVisuals()
    {
        bool isAlwaysOnTop = _settings.DesktopWidgetAlwaysOnTop;
        UnpinnedIcon.Visibility = isAlwaysOnTop ? Visibility.Collapsed : Visibility.Visible;
        PinnedIcon.Visibility = isAlwaysOnTop ? Visibility.Visible : Visibility.Collapsed;
        ToolTipService.SetToolTip(PinButton, isAlwaysOnTop ? "已始终在最前（点击取消置顶）" : "始终在最前");
    }

    private static bool AreSubtitleItemsEqual(
        IEnumerable<SubtitleItemSetting> left,
        IEnumerable<SubtitleItemSetting> right)
    {
        List<SubtitleItemSetting> leftNormalized = AppSettings.NormalizeSubtitleItems(left);
        List<SubtitleItemSetting> rightNormalized = AppSettings.NormalizeSubtitleItems(right);
        if (leftNormalized.Count != rightNormalized.Count)
        {
            return false;
        }

        for (int i = 0; i < leftNormalized.Count; i++)
        {
            if (!leftNormalized[i].ValueEquals(rightNormalized[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool AreDisabledHolidaysEqual(
        IDictionary<SubtitleKind, List<string>> left,
        IDictionary<SubtitleKind, List<string>> right)
    {
        Dictionary<SubtitleKind, List<string>> leftNormalized = AppSettings.NormalizeDisabledHolidays(left);
        Dictionary<SubtitleKind, List<string>> rightNormalized = AppSettings.NormalizeDisabledHolidays(right);
        if (leftNormalized.Count != rightNormalized.Count)
        {
            return false;
        }

        foreach ((SubtitleKind kind, List<string> leftNames) in leftNormalized)
        {
            if (!rightNormalized.TryGetValue(kind, out List<string>? rightNames)
                || !leftNames.SequenceEqual(rightNames, StringComparer.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private void SyncVisibilityAndPlacement(bool repositionFromSettings)
    {
        if (!_settings.DesktopWidgetEnabled)
        {
            if (AppWindow.IsVisible)
            {
                AppWindow.Hide();
            }

            return;
        }

        UpdateWindowBounds(repositionFromSettings);

        if (!AppWindow.IsVisible)
        {
            AppWindow.Show(false);
        }

        ApplyZOrder();
    }

    private void UpdateWindowBounds(bool useSettingsOrDefaultPosition)
    {
        if (!MonitorPlacementHelper.TryGetMonitorMetrics(
                _hwnd,
                preferCursorMonitor: false,
                out NativeMethods.RECT workArea,
                out double scale))
        {
            return;
        }

        int widthPx = (int)Math.Round(ComputeWidgetWidthDip() * scale);
        int heightPx = (int)Math.Round(ComputeWidgetHeightDip() * scale);

        int x;
        int y;

        if (!useSettingsOrDefaultPosition && AppWindow.IsVisible && NativeMethods.GetWindowRect(_hwnd, out NativeMethods.RECT currentRect))
        {
            x = currentRect.Left;
            y = currentRect.Top;
        }
        else if (_settings.DesktopWidgetX.HasValue
            && _settings.DesktopWidgetY.HasValue
            && IsPositionWithinVirtualScreen(_settings.DesktopWidgetX.Value, _settings.DesktopWidgetY.Value, widthPx, heightPx))
        {
            x = _settings.DesktopWidgetX.Value;
            y = _settings.DesktopWidgetY.Value;
        }
        else
        {
            int marginPx = (int)Math.Round(DefaultTopRightMarginDip * scale);
            x = workArea.Right - widthPx - marginPx;
            y = workArea.Top + marginPx;
        }

        AppWindow.MoveAndResize(new RectInt32(x, y, widthPx, heightPx));
    }

    private static bool IsPositionWithinVirtualScreen(int x, int y, int width, int height)
    {
        int vx = NativeMethods.GetSystemMetrics(NativeMethods.SM_XVIRTUALSCREEN);
        int vy = NativeMethods.GetSystemMetrics(NativeMethods.SM_YVIRTUALSCREEN);
        int vw = NativeMethods.GetSystemMetrics(NativeMethods.SM_CXVIRTUALSCREEN);
        int vh = NativeMethods.GetSystemMetrics(NativeMethods.SM_CYVIRTUALSCREEN);

        if (vw <= 0 || vh <= 0)
        {
            return true;
        }

        const int minVisiblePx = 64;
        return x + width - minVisiblePx >= vx
            && x + minVisiblePx <= vx + vw
            && y + height - minVisiblePx >= vy
            && y + minVisiblePx <= vy + vh;
    }

    private double ComputeWidgetWidthDip() =>
        BaseWidgetWidthDip + (_settings.ShowWeekNumbers ? WeekNumberColumnExtraWidthDip : 0);

    private double ComputeWidgetHeightDip()
    {
        int collapsedRows = Math.Clamp(CalendarGridService.MaxRowCount - _currentRowCount, 0, 2);
        return BaseWidgetHeightDip - collapsedRows * RowHeightStepDip;
    }

    private void RefreshCalendarGrid()
    {
        _currentToday = DateTime.Today;
        MonthGridResult result = _gridService.BuildMonthGrid(
            _displayYear,
            _displayMonth,
            _currentToday,
            _selectedDate,
            _settings);

        _currentCells = result.Cells;
        _currentRowCount = result.RowCount;
        CalendarGridRepeater.ItemsSource = _currentCells;
        WeekNumbersRepeater.ItemsSource = result.WeekNumbers;
        HeaderTitleText.Text = $"{_displayYear}年{_displayMonth}月";
        UpdateTodayButtonVisibility();

        if (AppWindow.IsVisible)
        {
            UpdateWindowBounds(useSettingsOrDefaultPosition: false);
            ApplyZOrder();
        }
    }

    private void UpdateTodayButtonVisibility()
    {
        bool isAtToday = _displayYear == _currentToday.Year
            && _displayMonth == _currentToday.Month
            && (!_selectedDate.HasValue || _selectedDate.Value.Date == _currentToday.Date);

        TodayButton.Visibility = isAtToday ? Visibility.Collapsed : Visibility.Visible;
    }

    private void CheckAndRefreshIfDateChanged()
    {
        DateTime today = DateTime.Today;
        if (today == _currentToday)
        {
            return;
        }

        DateTime previousToday = _currentToday;
        _currentToday = today;

        bool wasViewingPreviousTodayMonth =
            _displayYear == previousToday.Year && _displayMonth == previousToday.Month;

        if (wasViewingPreviousTodayMonth)
        {
            _displayYear = ClampYear(today.Year);
            _displayMonth = today.Month;
        }

        if (!_selectedDate.HasValue || _selectedDate.Value.Date == previousToday.Date)
        {
            _selectedDate = today;
        }

        RefreshCalendarGrid();
    }

    private void OnMidnightTimerTick(DispatcherQueueTimer sender, object args)
    {
        CheckAndRefreshIfDateChanged();
        ScheduleNextMidnightCheck();
    }

    private void ScheduleNextMidnightCheck()
    {
        DateTime now = DateTime.Now;
        DateTime nextMidnight = now.Date.AddDays(1);
        TimeSpan untilMidnight = nextMidnight - now + TimeSpan.FromMilliseconds(200);
        if (untilMidnight < TimeSpan.FromMilliseconds(200))
        {
            untilMidnight = TimeSpan.FromMilliseconds(200);
        }

        TimeSpan maxSlice = TimeSpan.FromSeconds(30);
        _midnightTimer.Interval = untilMidnight <= maxSlice ? untilMidnight : maxSlice;
        _midnightTimer.Start();
    }

    private void NavigateToMonth(int year, int month, DateTime? selectDate = null)
    {
        year = ClampYear(year);
        month = Math.Clamp(month, 1, 12);

        if (selectDate.HasValue)
        {
            _selectedDate = selectDate.Value.Date;
        }

        _displayYear = year;
        _displayMonth = month;
        _monthWheelAccumulator = 0;

        RefreshCalendarGrid();
    }

    private void StepMonth(int deltaMonths)
    {
        DateTime current = new(_displayYear, _displayMonth, 1);
        int minMonths = (MinSupportedYear - current.Year) * 12 + (1 - current.Month);
        int maxMonths = (MaxSupportedYear - current.Year) * 12 + (12 - current.Month);
        int clampedDelta = Math.Clamp(deltaMonths, minMonths, maxMonths);
        if (clampedDelta == 0)
        {
            return;
        }

        DateTime target = current.AddMonths(clampedDelta);
        NavigateToMonth(target.Year, target.Month);
    }

    private void OnHeaderDragBarPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (_settings.DesktopWidgetLocked || _settings.DesktopWidgetClickThrough)
        {
            return;
        }

        if (!e.GetCurrentPoint(HeaderDragBar).Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (!NativeMethods.GetCursorPos(out _dragStartCursor))
        {
            return;
        }

        _dragStartWindowPos = AppWindow.Position;
        _isDragging = true;
        HeaderDragBar.CapturePointer(e.Pointer);
        e.Handled = true;
    }

    private void OnHeaderDragBarPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_isDragging)
        {
            return;
        }

        if (!e.GetCurrentPoint(HeaderDragBar).Properties.IsLeftButtonPressed)
        {
            EndDragging(e.Pointer);
            return;
        }

        if (!NativeMethods.GetCursorPos(out NativeMethods.POINT currentCursor))
        {
            return;
        }

        int nextX = _dragStartWindowPos.X + (currentCursor.X - _dragStartCursor.X);
        int nextY = _dragStartWindowPos.Y + (currentCursor.Y - _dragStartCursor.Y);

        NativeMethods.SetWindowPos(
            _hwnd,
            IntPtr.Zero,
            nextX,
            nextY,
            0,
            0,
            NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);

        e.Handled = true;
    }

    private void OnHeaderDragBarPointerEnded(object sender, PointerRoutedEventArgs e)
    {
        if (!_isDragging)
        {
            return;
        }

        EndDragging(e.Pointer);
        e.Handled = true;
    }

    private void EndDragging(Pointer pointer)
    {
        _isDragging = false;
        HeaderDragBar.ReleasePointerCapture(pointer);
        SaveCurrentWindowPosition();
        ApplyZOrder();
    }

    private void OnTodayButtonClick(object sender, RoutedEventArgs e)
    {
        DateTime today = DateTime.Today;
        _currentToday = today;
        NavigateToMonth(today.Year, today.Month, selectDate: today);
    }

    private void OnPrevButtonClick(object sender, RoutedEventArgs e) => StepMonth(-1);

    private void OnNextButtonClick(object sender, RoutedEventArgs e) => StepMonth(1);

    private void OnLockButtonClick(object sender, RoutedEventArgs e)
    {
        bool nextLocked = !_settings.DesktopWidgetLocked;
        _settingsService.Update(s => s.DesktopWidgetLocked = nextLocked);
    }

    private void OnPinButtonClick(object sender, RoutedEventArgs e)
    {
        bool nextAlwaysOnTop = !_settings.DesktopWidgetAlwaysOnTop;
        _settingsService.Update(s => s.DesktopWidgetAlwaysOnTop = nextAlwaysOnTop);
    }

    private void OnMonthCalendarPointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        int delta = e.GetCurrentPoint(MonthCalendarPanel).Properties.MouseWheelDelta;
        if (delta == 0)
        {
            return;
        }

        if ((_monthWheelAccumulator > 0 && delta < 0) || (_monthWheelAccumulator < 0 && delta > 0))
        {
            _monthWheelAccumulator = 0;
        }

        _monthWheelAccumulator += delta;
        if (Math.Abs(_monthWheelAccumulator) >= WheelDeltaThreshold)
        {
            int steps = _monthWheelAccumulator / WheelDeltaThreshold;
            _monthWheelAccumulator %= WheelDeltaThreshold;
            StepMonth(-steps);
        }

        e.Handled = true;
    }

    private void OnDayCellTapped(object sender, TappedRoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: CalendarDayCell cell } || cell.IsPlaceholder)
        {
            return;
        }

        e.Handled = true;

        if (!cell.IsCurrentMonth)
        {
            int targetYear = cell.Date.Year;
            if (targetYear is < MinSupportedYear or > MaxSupportedYear)
            {
                return;
            }

            NavigateToMonth(cell.Date.Year, cell.Date.Month, selectDate: cell.Date);
            return;
        }

        _selectedDate = cell.Date;
        foreach (CalendarDayCell item in _currentCells)
        {
            item.IsSelected = item.Date == cell.Date;
        }

        UpdateTodayButtonVisibility();
    }

    private void OnDayCellPointerEntered(object sender, PointerRoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: CalendarDayCell { IsPlaceholder: true } })
        {
            return;
        }

        SetHoverLayerOpacity(sender, 1.0);
    }

    private void OnDayCellPointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: CalendarDayCell { IsPlaceholder: true } })
        {
            return;
        }

        SetHoverLayerOpacity(sender, 0.0);
    }

    private static void SetHoverLayerOpacity(object sender, double opacity)
    {
        if (sender is Panel { Children.Count: > 0 } panel && panel.Children[0] is UIElement hoverLayer)
        {
            hoverLayer.Opacity = opacity;
        }
    }

    private static int ClampYear(int year) =>
        Math.Clamp(year, MinSupportedYear, MaxSupportedYear);
}
