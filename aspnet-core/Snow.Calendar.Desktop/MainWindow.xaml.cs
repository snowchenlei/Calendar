using System.Diagnostics;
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

public sealed partial class MainWindow : Window
{
    private const double BaseFlyoutWidthDip = 368;
    private const double WeekNumberColumnExtraWidthDip = 34;
    private const double BaseFlyoutHeightDip = 392;
    private const double WorkAreaMarginDip = 12;

    private const int MinSupportedYear = 1901;
    private const int MaxSupportedYear = 2100;
    private const int WheelDeltaThreshold = 120;
    private const int YearPageSize = 12;
    private const double FadeInDurationMs = 120;
    private const double FadeOutDurationMs = 110;
    private const int FadeInWarmupFrames = 2;

    private enum CalendarViewMode
    {
        MonthGrid,
        MonthPicker,
        YearPicker
    }

    private enum FadeMode
    {
        None,
        MainFadeIn,
        DetailFadeIn,
        DetailFadeOut,
        FlyoutFadeOut
    }

    private readonly CalendarGridService _gridService;
    private readonly SettingsService _settingsService;
    private readonly CustomHolidayService _customHolidayService;
    private readonly OfflineResource _resource;
    private readonly IntPtr _hwnd;
    private readonly DayDetailWindow _detailWindow;
    private readonly DispatcherQueueTimer _midnightTimer;

    private AppSettings _settings;
    private DateTime _currentToday;
    private int _displayYear;
    private int _displayMonth;
    private DateTime? _selectedDate;
    private bool _isDetailOpen;
    private DateTime? _detailDate;
    private RectInt32 _lastMainRectPx;
    private NativeMethods.RECT _lastWorkAreaPx;
    private double _lastScale = 1.0;
    private FadeMode _fadeMode = FadeMode.None;
    private long _fadeStartTimestamp;
    private double _fadeDurationMs;
    private byte _fadeFromAlpha;
    private byte _fadeToAlpha;
    private byte _mainAlpha = 255;
    private byte _detailAlpha = 255;
    private bool _fadeIncludesDetail;
    private int _fadeWarmupFramesRemaining;
    private bool _isMainCloaked;
    private bool _isDetailCloaked;

    private CalendarViewMode _viewMode = CalendarViewMode.MonthGrid;
    private int _pickerYear;
    private int _pickerYearPageStart;

    private IReadOnlyList<CalendarDayCell> _currentCells = [];
    private readonly List<Grid> _pickerCells = new(YearPageSize);
    private int _currentRowCount = CalendarGridService.MaxRowCount;
    private int _monthWheelAccumulator;
    private int _pickerWheelAccumulator;
    private DateTime _lastDeactivatedUtc = DateTime.MinValue;
    private bool _isExiting;

    public event Action? SettingsRequested;

    public MainWindow(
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
        InitializeComponent();

        _hwnd = WindowNative.GetWindowHandle(this);
        ConfigureFlyoutWindow();
        InitializePickerGridCells();

        _detailWindow = new DayDetailWindow(_hwnd);
        _detailWindow.CloseRequested += OnDetailWindowCloseRequested;
        _detailWindow.Deactivated += OnDetailWindowDeactivated;

        _currentToday = DateTime.Today;
        _displayYear = _currentToday.Year;
        _displayMonth = _currentToday.Month;
        _selectedDate = _currentToday;
        _pickerYear = _displayYear;
        _pickerYearPageStart = AlignYearPageStart(_displayYear);

        ApplySettingsVisuals();
        RefreshCalendarGrid();
        UpdateViewModeUI();

        _settingsService.SettingsChanged += OnSettingsChanged;
        _customHolidayService.RulesChanged += OnHolidaysUpdated;
        _resource.HolidaysUpdated += OnHolidaysUpdated;

        _midnightTimer = DispatcherQueue.CreateTimer();
        _midnightTimer.IsRepeating = false;
        _midnightTimer.Tick += OnMidnightTimerTick;
        ScheduleNextMidnightCheck();

        Activated += OnWindowActivated;
    }

    public void ToggleFlyout()
    {
        if (_fadeMode == FadeMode.FlyoutFadeOut)
        {
            return;
        }

        if (AppWindow.IsVisible)
        {
            HideFlyout();
            return;
        }

        // 点击托盘图标时，系统会先触发一次失焦隐藏，紧接着才派发 WM_LBUTTONUP；
        // 若距上次失焦不足 250ms，视为点击托盘关闭，避免重新弹出。
        if ((DateTime.UtcNow - _lastDeactivatedUtc).TotalMilliseconds < 250)
        {
            return;
        }

        ShowFlyout();
    }

    public void ShowFlyout()
    {
        CancelFadeAnimation();
        CheckAndRefreshIfDateChanged();
        CloseDayDetailImmediate();

        if (_viewMode != CalendarViewMode.MonthGrid)
        {
            SetViewMode(CalendarViewMode.MonthGrid);
        }

        PositionAtWorkAreaBottomRight(useCursorMonitor: true);
        SetMainCloaked(true);
        SetMainAlpha(0);
        AppWindow.Show(true);
        RootGrid.UpdateLayout();
        NativeMethods.SetForegroundWindow(_hwnd);
        RootGrid.Focus(FocusState.Programmatic);

        bool shouldExpandDetail = _settings.IsDayDetailExpanded;
        if (shouldExpandDetail)
        {
            DateTime targetDate = (_selectedDate ?? _currentToday).Date;
            _detailDate = targetDate;
            _isDetailOpen = true;
            RenderDayDetail(targetDate);
            SetDetailCloaked(true);
            SetDetailAlpha(0);

            (int mainVisibleLeftPx, int frameInsetXPx) = GetMainVisibleHorizontalMetrics();
            _detailWindow.ShowNextTo(_lastMainRectPx, mainVisibleLeftPx, frameInsetXPx, _lastWorkAreaPx.Left, _lastScale);
        }

        StartFadeAnimation(
            FadeMode.MainFadeIn,
            fromAlpha: 0,
            toAlpha: 255,
            FadeInDurationMs,
            includesDetail: shouldExpandDetail,
            warmupFrames: FadeInWarmupFrames);
    }

    public void HideFlyout()
    {
        if (_fadeMode == FadeMode.FlyoutFadeOut)
        {
            return;
        }

        bool mainVisible = AppWindow.IsVisible;
        bool detailVisible = _detailWindow.IsVisible;
        if (!mainVisible && !detailVisible)
        {
            CloseDayDetailImmediate();
            return;
        }

        _isDetailOpen = false;
        _detailDate = null;

        byte startAlpha = mainVisible ? _mainAlpha : _detailAlpha;
        if (startAlpha == 0)
        {
            CompleteFlyoutHideImmediate();
            return;
        }

        StartFadeAnimation(FadeMode.FlyoutFadeOut, startAlpha, toAlpha: 0, FadeOutDurationMs, includesDetail: detailVisible);
    }

    public void NotifySystemTimeChanged()
    {
        CheckAndRefreshIfDateChanged();
        ScheduleNextMidnightCheck();
    }

    public void ForceClose()
    {
        _isExiting = true;
        CancelFadeAnimation();
        _settingsService.SettingsChanged -= OnSettingsChanged;
        _customHolidayService.RulesChanged -= OnHolidaysUpdated;
        _resource.HolidaysUpdated -= OnHolidaysUpdated;
        _detailWindow.CloseRequested -= OnDetailWindowCloseRequested;
        _detailWindow.Deactivated -= OnDetailWindowDeactivated;
        _detailWindow.ForceClose();
        _midnightTimer.Stop();
        Close();
    }

    private void ConfigureFlyoutWindow()
    {
        SystemBackdrop = new AlwaysActiveDesktopAcrylicBackdrop(_hwnd);
        ExtendsContentIntoTitleBar = true;

        AppWindow.IsShownInSwitchers = false;
        AppWindow.Closing += (_, args) =>
        {
            if (!_isExiting)
            {
                args.Cancel = true;
                HideFlyout();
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

        int disableTransitions = 1;
        NativeMethods.DwmSetWindowAttribute(
            _hwnd,
            NativeMethods.DWMWA_TRANSITIONS_FORCEDISABLED,
            ref disableTransitions,
            sizeof(int));

        nint exStyle = NativeMethods.GetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE);
        NativeMethods.SetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE, exStyle | NativeMethods.WS_EX_LAYERED);
        SetMainAlpha(255);

        AppWindow.Hide();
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
        if (_viewMode != CalendarViewMode.MonthGrid)
        {
            RefreshPickerItems();
        }
        if (_isDetailOpen && _detailDate.HasValue)
        {
            RenderDayDetail(_detailDate.Value);
        }
        UpdateHeaderTitle();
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

        // 最长每 30 秒巡检一次以消除系统睡眠/挂起带来的相对计时漂移，临近零点时精准对齐到 00:00:00.2。
        TimeSpan maxSlice = TimeSpan.FromSeconds(30);
        _midnightTimer.Interval = untilMidnight <= maxSlice ? untilMidnight : maxSlice;
        _midnightTimer.Start();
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
            if (_isDetailOpen && _detailDate.HasValue)
            {
                RenderDayDetail(_detailDate.Value);
            }
        });
    }

    private void OnSettingsChanged(AppSettings updatedSettings)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_isExiting)
            {
                return;
            }

            _settings = updatedSettings;
            ApplySettingsVisuals();
            RefreshCalendarGrid();
            if (_isDetailOpen && _detailDate.HasValue)
            {
                RenderDayDetail(_detailDate.Value);
            }
            ResizeIfVisible();
        });
    }

    private void ApplySettingsVisuals()
    {
        ElementTheme theme = _settings.ToElementTheme();
        RootGrid.RequestedTheme = theme;
        _detailWindow.ApplyTheme(theme);
        WeekdayHeaderRepeater.ItemsSource = CalendarGridService.BuildWeekdayHeaders(_settings.FirstDayOfWeek);

        Visibility weekVisibility = _settings.ShowWeekNumbers ? Visibility.Visible : Visibility.Collapsed;
        WeekNumberHeaderPanel.Visibility = weekVisibility;
        WeekNumberColumnPanel.Visibility = weekVisibility;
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
        UpdateCalendarRowHeights();
        UpdateHeaderTitle();
        UpdateTodayButtonVisibility();
        ResizeIfVisible();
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

        if (_viewMode != CalendarViewMode.MonthGrid)
        {
            _viewMode = CalendarViewMode.MonthGrid;
            UpdateViewModeUI();
        }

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

    private void JumpToToday()
    {
        DateTime today = DateTime.Today;
        _currentToday = today;
        bool keepDetailOpen = _isDetailOpen;
        NavigateToMonth(today.Year, today.Month, selectDate: today);
        if (keepDetailOpen)
        {
            OpenOrUpdateDayDetail(today);
        }
        RootGrid.Focus(FocusState.Programmatic);
    }

    private void SetViewMode(CalendarViewMode mode)
    {
        if (mode == CalendarViewMode.MonthPicker && _viewMode == CalendarViewMode.MonthGrid)
        {
            _pickerYear = _displayYear;
        }
        else if (mode == CalendarViewMode.YearPicker)
        {
            _pickerYearPageStart = AlignYearPageStart(_pickerYear);
        }

        _viewMode = mode;
        _monthWheelAccumulator = 0;
        _pickerWheelAccumulator = 0;

        if (_viewMode != CalendarViewMode.MonthGrid)
        {
            RefreshPickerItems();
        }

        UpdateViewModeUI();
    }

    private void UpdateViewModeUI()
    {
        bool isGrid = _viewMode == CalendarViewMode.MonthGrid;
        MonthCalendarPanel.Visibility = isGrid ? Visibility.Visible : Visibility.Collapsed;
        YearMonthPickerPanel.Visibility = isGrid ? Visibility.Collapsed : Visibility.Visible;
        HeaderChevronIcon.Glyph = isGrid ? "\uE70D" : "\uE70E";
        UpdateHeaderTitle();
        UpdateTodayButtonVisibility();
        ResizeIfVisible();
    }

    private void UpdateTodayButtonVisibility()
    {
        bool isAtToday = _viewMode == CalendarViewMode.MonthGrid
            && _displayYear == _currentToday.Year
            && _displayMonth == _currentToday.Month
            && (!_selectedDate.HasValue || _selectedDate.Value.Date == _currentToday.Date);

        TodayButton.Visibility = isAtToday ? Visibility.Collapsed : Visibility.Visible;
    }

    private void UpdateHeaderTitle()
    {
        HeaderTitleText.Text = _viewMode switch
        {
            CalendarViewMode.MonthGrid => $"{_displayYear}年{_displayMonth}月",
            CalendarViewMode.MonthPicker => $"{_pickerYear}年",
            CalendarViewMode.YearPicker => $"{_pickerYearPageStart}年 - {Math.Min(MaxSupportedYear, _pickerYearPageStart + YearPageSize - 1)}年",
            _ => $"{_displayYear}年{_displayMonth}月"
        };
    }

    private void RefreshPickerItems()
    {
        if (_viewMode == CalendarViewMode.MonthPicker)
        {
            List<PickerItem> months = new(12);
            for (int m = 1; m <= 12; m++)
            {
                months.Add(new PickerItem
                {
                    Value = m,
                    Label = $"{m}月",
                    IsHighlighted = _pickerYear == _displayYear && m == _displayMonth
                });
            }

            ApplyPickerItems(months);
        }
        else if (_viewMode == CalendarViewMode.YearPicker)
        {
            int endYear = Math.Min(MaxSupportedYear, _pickerYearPageStart + YearPageSize - 1);
            int startYear = Math.Max(MinSupportedYear, endYear - YearPageSize + 1);
            _pickerYearPageStart = startYear;

            List<PickerItem> years = new(YearPageSize);
            for (int y = startYear; y <= endYear; y++)
            {
                years.Add(new PickerItem
                {
                    Value = y,
                    Label = $"{y}年",
                    IsHighlighted = y == _pickerYear
                });
            }

            ApplyPickerItems(years);
        }

        UpdateHeaderTitle();
    }

    private void InitializePickerGridCells()
    {
        var template = (DataTemplate)YearMonthPickerPanel.Resources["PickerCellTemplate"];
        for (int i = 0; i < YearPageSize; i++)
        {
            var cellGrid = (Grid)template.LoadContent();
            Grid.SetRow(cellGrid, i / 4);
            Grid.SetColumn(cellGrid, i % 4);
            YearMonthPickerPanel.Children.Add(cellGrid);
            _pickerCells.Add(cellGrid);
        }
    }

    private void ApplyPickerItems(IReadOnlyList<PickerItem> items)
    {
        for (int i = 0; i < _pickerCells.Count; i++)
        {
            Grid cellGrid = _pickerCells[i];
            if (i >= items.Count)
            {
                cellGrid.Visibility = Visibility.Collapsed;
                cellGrid.DataContext = null;
                cellGrid.Tag = null;
                continue;
            }

            PickerItem item = items[i];
            cellGrid.Visibility = Visibility.Visible;
            cellGrid.DataContext = item;
            cellGrid.Tag = item;
        }
    }

    private void OnHeaderPickerButtonClick(object sender, RoutedEventArgs e)
    {
        switch (_viewMode)
        {
            case CalendarViewMode.MonthGrid:
                SetViewMode(CalendarViewMode.MonthPicker);
                break;

            case CalendarViewMode.MonthPicker:
                SetViewMode(CalendarViewMode.YearPicker);
                break;

            case CalendarViewMode.YearPicker:
                SetViewMode(CalendarViewMode.MonthGrid);
                break;
        }
    }

    private void OnTodayButtonClick(object sender, RoutedEventArgs e)
    {
        JumpToToday();
    }

    private void OnPrevButtonClick(object sender, RoutedEventArgs e)
    {
        StepActiveView(-1);
    }

    private void OnNextButtonClick(object sender, RoutedEventArgs e)
    {
        StepActiveView(1);
    }

    private void OnSettingsButtonClick(object sender, RoutedEventArgs e)
    {
        HideFlyout();
        SettingsRequested?.Invoke();
    }

    private void StepActiveView(int direction)
    {
        switch (_viewMode)
        {
            case CalendarViewMode.MonthGrid:
                StepMonth(direction);
                break;

            case CalendarViewMode.MonthPicker:
                _pickerYear = ClampYear(_pickerYear + direction);
                RefreshPickerItems();
                break;

            case CalendarViewMode.YearPicker:
                _pickerYearPageStart = Math.Clamp(
                    _pickerYearPageStart + direction * YearPageSize,
                    MinSupportedYear,
                    MaxSupportedYear - YearPageSize + 1);
                RefreshPickerItems();
                break;
        }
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
            // 向上滚动（delta > 0）切换至上月，向下滚动（delta < 0）切换至下月
            StepMonth(-steps);
        }

        e.Handled = true;
    }

    private void OnPickerPointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        int delta = e.GetCurrentPoint(YearMonthPickerPanel).Properties.MouseWheelDelta;
        if (delta == 0)
        {
            return;
        }

        if ((_pickerWheelAccumulator > 0 && delta < 0) || (_pickerWheelAccumulator < 0 && delta > 0))
        {
            _pickerWheelAccumulator = 0;
        }

        _pickerWheelAccumulator += delta;
        if (Math.Abs(_pickerWheelAccumulator) >= WheelDeltaThreshold)
        {
            int steps = _pickerWheelAccumulator / WheelDeltaThreshold;
            _pickerWheelAccumulator %= WheelDeltaThreshold;
            StepActiveView(steps > 0 ? -1 : 1);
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

        bool isSameDetailDate = _isDetailOpen && _detailDate.HasValue && _detailDate.Value.Date == cell.Date.Date;

        // 点击非本月补齐日期：自动切换到该日期所属月份；若点击的正是当前已展开详情的同日期则收起详情，否则展开/刷新详情
        if (!cell.IsCurrentMonth)
        {
            int targetYear = cell.Date.Year;
            if (targetYear is < MinSupportedYear or > MaxSupportedYear)
            {
                return;
            }

            NavigateToMonth(cell.Date.Year, cell.Date.Month, selectDate: cell.Date);
            if (isSameDetailDate)
            {
                CloseDayDetail(persistState: true);
            }
            else
            {
                OpenOrUpdateDayDetail(cell.Date);
            }
            return;
        }

        // 再次点击当前已展开详情的同一日期：收起详情栏并记住状态
        if (isSameDetailDate)
        {
            CloseDayDetail(persistState: true);
            return;
        }

        // 点击本月日期：切换独立选中高亮态并展开/切换左侧单日详情栏
        _selectedDate = cell.Date;
        foreach (CalendarDayCell item in _currentCells)
        {
            item.IsSelected = item.Date == cell.Date;
        }

        UpdateTodayButtonVisibility();
        OpenOrUpdateDayDetail(cell.Date);
    }

    private void OnDetailWindowCloseRequested()
    {
        CloseDayDetail(persistState: true);
        if (AppWindow.IsVisible)
        {
            NativeMethods.SetForegroundWindow(_hwnd);
            RootGrid.Focus(FocusState.Programmatic);
        }
    }

    private void OnDetailWindowDeactivated()
    {
        ScheduleFocusLostCheck();
    }

    private void OnCalendarGridHostSizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateCalendarRowHeights();
    }

    private void OpenOrUpdateDayDetail(DateTime date)
    {
        bool wasVisible = _detailWindow.IsVisible && _fadeMode != FadeMode.DetailFadeOut;
        _detailDate = date.Date;
        _isDetailOpen = true;
        PersistDetailExpandedState(true);
        RenderDayDetail(_detailDate.Value);

        if (AppWindow.IsVisible)
        {
            if (_fadeMode == FadeMode.MainFadeIn)
            {
                SetMainCloaked(false);
                SetMainAlpha(255);
                if (_fadeIncludesDetail)
                {
                    SetDetailCloaked(false);
                    SetDetailAlpha(255);
                }
            }

            (int mainVisibleLeftPx, int frameInsetXPx) = GetMainVisibleHorizontalMetrics();
            if (!wasVisible)
            {
                bool isNewlyShown = !_detailWindow.IsVisible;
                byte startAlpha = isNewlyShown ? (byte)0 : _detailAlpha;
                if (isNewlyShown)
                {
                    SetDetailCloaked(true);
                }

                SetDetailAlpha(startAlpha);
                _detailWindow.ShowNextTo(_lastMainRectPx, mainVisibleLeftPx, frameInsetXPx, _lastWorkAreaPx.Left, _lastScale);
                StartFadeAnimation(
                    FadeMode.DetailFadeIn,
                    startAlpha,
                    toAlpha: 255,
                    FadeInDurationMs,
                    includesDetail: true,
                    warmupFrames: isNewlyShown ? FadeInWarmupFrames : 0);
            }
            else
            {
                _detailWindow.PositionNextTo(_lastMainRectPx, mainVisibleLeftPx, frameInsetXPx, _lastWorkAreaPx.Left, _lastScale);
            }
        }
    }

    private void CloseDayDetail(bool persistState = false)
    {
        _isDetailOpen = false;
        _detailDate = null;

        if (persistState)
        {
            PersistDetailExpandedState(false);
        }

        if (!_detailWindow.IsVisible)
        {
            return;
        }

        if (_fadeMode == FadeMode.FlyoutFadeOut)
        {
            return;
        }

        if (_fadeMode == FadeMode.MainFadeIn)
        {
            SetMainCloaked(false);
            SetMainAlpha(255);
        }

        SetDetailCloaked(false);
        StartFadeAnimation(FadeMode.DetailFadeOut, _detailAlpha, toAlpha: 0, FadeOutDurationMs, includesDetail: true);
    }

    private void PersistDetailExpandedState(bool expanded)
    {
        if (_settings.IsDayDetailExpanded == expanded)
        {
            return;
        }

        _settings.IsDayDetailExpanded = expanded;
        _settingsService.Update(s => s.IsDayDetailExpanded = expanded);
    }

    private void CloseDayDetailImmediate()
    {
        _isDetailOpen = false;
        _detailDate = null;
        _detailWindow.HideDetail();
        _isDetailCloaked = false;
        SetDetailAlpha(255);
    }

    private void SetMainAlpha(byte alpha)
    {
        _mainAlpha = alpha;
        NativeMethods.SetLayeredWindowAttributes(_hwnd, 0, alpha, NativeMethods.LWA_ALPHA);
    }

    private void SetDetailAlpha(byte alpha)
    {
        _detailAlpha = alpha;
        _detailWindow.SetAlpha(alpha);
    }

    private void SetMainCloaked(bool cloaked)
    {
        if (_isMainCloaked == cloaked)
        {
            return;
        }

        _isMainCloaked = cloaked;
        int value = cloaked ? 1 : 0;
        NativeMethods.DwmSetWindowAttribute(_hwnd, NativeMethods.DWMWA_CLOAK, ref value, sizeof(int));
    }

    private void SetDetailCloaked(bool cloaked)
    {
        if (_isDetailCloaked == cloaked)
        {
            return;
        }

        _isDetailCloaked = cloaked;
        _detailWindow.SetCloaked(cloaked);
    }

    private void StartFadeAnimation(
        FadeMode mode,
        byte fromAlpha,
        byte toAlpha,
        double durationMs,
        bool includesDetail,
        int warmupFrames = 0)
    {
        CancelFadeAnimation();

        _fadeMode = mode;
        _fadeFromAlpha = fromAlpha;
        _fadeToAlpha = toAlpha;
        _fadeDurationMs = durationMs;
        _fadeIncludesDetail = includesDetail;
        _fadeWarmupFramesRemaining = warmupFrames;
        _fadeStartTimestamp = Stopwatch.GetTimestamp();

        CompositionTarget.Rendering += OnFadeAnimationFrame;
    }

    private void CancelFadeAnimation()
    {
        if (_fadeMode != FadeMode.None)
        {
            CompositionTarget.Rendering -= OnFadeAnimationFrame;
            _fadeMode = FadeMode.None;
            _fadeIncludesDetail = false;
            _fadeWarmupFramesRemaining = 0;
        }
    }

    private void OnFadeAnimationFrame(object? sender, object e)
    {
        if (_isExiting || _fadeMode == FadeMode.None)
        {
            CancelFadeAnimation();
            return;
        }

        if (_fadeWarmupFramesRemaining > 0)
        {
            _fadeWarmupFramesRemaining--;
            if (_fadeWarmupFramesRemaining == 0)
            {
                if (_fadeMode == FadeMode.MainFadeIn)
                {
                    SetMainCloaked(false);
                }

                if (_fadeIncludesDetail)
                {
                    SetDetailCloaked(false);
                }

                _fadeStartTimestamp = Stopwatch.GetTimestamp();
            }

            return;
        }

        double elapsedMs = Stopwatch.GetElapsedTime(_fadeStartTimestamp).TotalMilliseconds;
        double t = Math.Clamp(elapsedMs / _fadeDurationMs, 0.0, 1.0);
        // Cubic ease-out 曲线，淡入淡出更自然顺滑
        double eased = 1.0 - Math.Pow(1.0 - t, 3);
        byte alpha = (byte)Math.Round(_fadeFromAlpha + (_fadeToAlpha - _fadeFromAlpha) * eased);

        switch (_fadeMode)
        {
            case FadeMode.MainFadeIn:
                SetMainAlpha(alpha);
                if (_fadeIncludesDetail)
                {
                    SetDetailAlpha(alpha);
                }
                break;

            case FadeMode.DetailFadeIn:
            case FadeMode.DetailFadeOut:
                SetDetailAlpha(alpha);
                break;

            case FadeMode.FlyoutFadeOut:
                SetMainAlpha(alpha);
                if (_fadeIncludesDetail)
                {
                    SetDetailAlpha(alpha);
                }
                break;
        }

        if (t < 1.0)
        {
            return;
        }

        FadeMode finishedMode = _fadeMode;
        CancelFadeAnimation();

        if (finishedMode == FadeMode.DetailFadeOut)
        {
            _detailWindow.HideDetail();
            SetDetailAlpha(255);
        }
        else if (finishedMode == FadeMode.FlyoutFadeOut)
        {
            CompleteFlyoutHideImmediate();
        }
    }

    private void CompleteFlyoutHideImmediate()
    {
        bool mainVisible = AppWindow.IsVisible;
        bool detailVisible = _detailWindow.IsVisible;

        if (mainVisible && detailVisible)
        {
            const uint hideFlags =
                NativeMethods.SWP_HIDEWINDOW
                | NativeMethods.SWP_NOMOVE
                | NativeMethods.SWP_NOSIZE
                | NativeMethods.SWP_NOZORDER
                | NativeMethods.SWP_NOACTIVATE;

            IntPtr hdwp = NativeMethods.BeginDeferWindowPos(2);
            if (hdwp != IntPtr.Zero)
            {
                hdwp = NativeMethods.DeferWindowPos(hdwp, _detailWindow.Hwnd, IntPtr.Zero, 0, 0, 0, 0, hideFlags);
                if (hdwp != IntPtr.Zero)
                {
                    hdwp = NativeMethods.DeferWindowPos(hdwp, _hwnd, IntPtr.Zero, 0, 0, 0, 0, hideFlags);
                }

                if (hdwp != IntPtr.Zero)
                {
                    NativeMethods.EndDeferWindowPos(hdwp);
                }
            }
        }

        CloseDayDetailImmediate();
        if (AppWindow.IsVisible)
        {
            AppWindow.Hide();
        }

        SetMainCloaked(false);
        SetMainAlpha(255);
    }

    private void RenderDayDetail(DateTime date)
    {
        CalendarDayDetail detail = _gridService.BuildDayDetail(date, _currentToday, _settings);
        _detailWindow.UpdateDetail(detail);
    }

    private void UpdateCalendarRowHeights()
    {
        double availableHeight = CalendarGridHost.ActualHeight;
        if (availableHeight <= 0 || _currentRowCount <= 0)
        {
            return;
        }

        double rowSpacing = CalendarGridLayout.MinRowSpacing;
        double targetRowHeight = Math.Floor((availableHeight - rowSpacing * (_currentRowCount - 1)) / _currentRowCount);
        targetRowHeight = Math.Max(44, targetRowHeight);

        if (Math.Abs(CalendarGridLayout.MinItemHeight - targetRowHeight) >= 0.5)
        {
            CalendarGridLayout.MinItemHeight = targetRowHeight;
            WeekNumbersLayout.MinItemHeight = targetRowHeight;
        }
    }

    private void OnPickerCellTapped(object sender, TappedRoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: PickerItem item })
        {
            return;
        }

        e.Handled = true;

        if (_viewMode == CalendarViewMode.YearPicker)
        {
            _pickerYear = ClampYear(item.Value);
            SetViewMode(CalendarViewMode.MonthPicker);
        }
        else if (_viewMode == CalendarViewMode.MonthPicker)
        {
            NavigateToMonth(_pickerYear, item.Value);
        }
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

    private void OnPickerCellPointerEntered(object sender, PointerRoutedEventArgs e) =>
        SetHoverLayerOpacity(sender, 1.0);

    private void OnPickerCellPointerExited(object sender, PointerRoutedEventArgs e) =>
        SetHoverLayerOpacity(sender, 0.0);

    private static void SetHoverLayerOpacity(object sender, double opacity)
    {
        if (sender is Panel { Children.Count: > 0 } panel && panel.Children[0] is UIElement hoverLayer)
        {
            hoverLayer.Opacity = opacity;
        }
    }

    private void ResizeIfVisible()
    {
        if (AppWindow.IsVisible)
        {
            PositionAtWorkAreaBottomRight(useCursorMonitor: false);
        }
    }

    private double ComputeFlyoutWidthDip() =>
        BaseFlyoutWidthDip
        + (_settings.ShowWeekNumbers ? WeekNumberColumnExtraWidthDip : 0);

    private double ComputeFlyoutHeightDip() => BaseFlyoutHeightDip;

    private void PositionAtWorkAreaBottomRight(bool useCursorMonitor)
    {
        if (!MonitorPlacementHelper.TryGetMonitorMetrics(
                _hwnd,
                preferCursorMonitor: useCursorMonitor,
                out NativeMethods.RECT workArea,
                out double scale))
        {
            return;
        }

        int widthPx = (int)Math.Round(ComputeFlyoutWidthDip() * scale);
        int heightPx = (int)Math.Round(ComputeFlyoutHeightDip() * scale);
        int marginPx = (int)Math.Round(WorkAreaMarginDip * scale);

        int x = workArea.Right - widthPx - marginPx;
        int y = workArea.Bottom - heightPx - marginPx;

        _lastMainRectPx = new RectInt32(x, y, widthPx, heightPx);
        _lastWorkAreaPx = workArea;
        _lastScale = scale;

        AppWindow.MoveAndResize(_lastMainRectPx);

        if (_isDetailOpen)
        {
            (int mainVisibleLeftPx, int frameInsetXPx) = GetMainVisibleHorizontalMetrics();
            _detailWindow.PositionNextTo(_lastMainRectPx, mainVisibleLeftPx, frameInsetXPx, _lastWorkAreaPx.Left, _lastScale);
        }
    }

    private (int VisibleLeftPx, int FrameInsetXPx) GetMainVisibleHorizontalMetrics()
    {
        if (NativeMethods.GetWindowRect(_hwnd, out NativeMethods.RECT windowRect)
            && NativeMethods.DwmGetWindowAttribute(
                _hwnd,
                NativeMethods.DWMWA_EXTENDED_FRAME_BOUNDS,
                out NativeMethods.RECT extendedBounds,
                Marshal.SizeOf<NativeMethods.RECT>()) == 0)
        {
            int frameInsetX = Math.Max(0, windowRect.Right - extendedBounds.Right);
            return (extendedBounds.Left, frameInsetX);
        }

        return (_lastMainRectPx.X, 0);
    }

    private void OnWindowActivated(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState == WindowActivationState.Deactivated)
        {
            ScheduleFocusLostCheck();
        }
    }

    private void ScheduleFocusLostCheck()
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_isExiting || !AppWindow.IsVisible || _fadeMode == FadeMode.FlyoutFadeOut)
            {
                return;
            }

            IntPtr foreground = NativeMethods.GetForegroundWindow();
            if (foreground == _hwnd || foreground == _detailWindow.Hwnd)
            {
                return;
            }

            _lastDeactivatedUtc = DateTime.UtcNow;
            if (_settings.AutoCloseOnFocusLost)
            {
                HideFlyout();
            }
        });
    }

    private void OnRootGridKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Escape)
        {
            e.Handled = true;
            if (_viewMode != CalendarViewMode.MonthGrid)
            {
                SetViewMode(CalendarViewMode.MonthGrid);
                return;
            }

            if (_isDetailOpen)
            {
                CloseDayDetail(persistState: true);
                return;
            }

            HideFlyout();
        }
    }

    private static int ClampYear(int year) =>
        Math.Clamp(year, MinSupportedYear, MaxSupportedYear);

    private static int AlignYearPageStart(int year)
    {
        int clamped = ClampYear(year);
        int aligned = clamped - ((clamped - 2020) % YearPageSize + YearPageSize) % YearPageSize;
        return Math.Clamp(aligned, MinSupportedYear, MaxSupportedYear - YearPageSize + 1);
    }
}
