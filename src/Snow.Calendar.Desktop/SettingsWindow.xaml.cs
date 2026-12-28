using System.Collections.ObjectModel;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Snow.Calendar.Common;
using Snow.Calendar.Common.Model;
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
    private const double WindowWidthDip = 700;
    private const double WindowHeightDip = 580;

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
    private readonly CustomHolidayService _customHolidayService;
    private readonly StartupService _startupService;
    private readonly UpdateService _updateService;
    private readonly HolidaySyncService _holidaySyncService;
    private readonly OfflineResource _resource;
    private readonly Action _requestAppExit;
    private readonly IntPtr _hwnd;
    private readonly ObservableCollection<SubtitleSettingRow> _subtitleRows = [];
    private readonly ObservableCollection<CustomHolidayRuleRow> _customHolidayRows = [];
    private HashSet<SubtitleKind>? _preSearchExpandedKinds;
    private CancellationTokenSource? _updateOperationCts;
    private CancellationTokenSource? _holidaySyncCts;
    private AppUpdateInfo? _pendingUpdate;
    private bool _isUpdateBusy;
    private bool _isDownloadingUpdate;
    private bool _isHolidaySyncBusy;
    private bool _isSyncingUi = true;
    private bool _isClosed;

    public SettingsWindow(
        SettingsService settingsService,
        CustomHolidayService customHolidayService,
        StartupService startupService,
        UpdateService updateService,
        HolidaySyncService holidaySyncService,
        OfflineResource resource,
        Action requestAppExit)
    {
        _settingsService = settingsService;
        _customHolidayService = customHolidayService;
        _startupService = startupService;
        _updateService = updateService;
        _holidaySyncService = holidaySyncService;
        _resource = resource;
        _requestAppExit = requestAppExit;
        InitializeComponent();

        SubtitleListView.ItemsSource = _subtitleRows;
        CustomHolidayListRepeater.ItemsSource = _customHolidayRows;

        _hwnd = WindowNative.GetWindowHandle(this);
        ConfigureWindow();
        InitializeUpdateSection();
        InitializeHolidaySyncSection();
        SyncCustomHolidayRows();
        SyncUiFromSettings(_settingsService.Current);

        _settingsService.SettingsChanged += OnSettingsChanged;
        _customHolidayService.RulesChanged += OnCustomHolidayRulesChanged;
        _updateService.UpdateStateChanged += OnUpdateStateChanged;
        _holidaySyncService.SyncStateChanged += OnHolidaySyncStateChanged;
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
            ShowHolidayAdjustmentsToggle.IsOn = settings.ShowHolidayAdjustments;
            ShowWeekNumbersToggle.IsOn = settings.ShowWeekNumbers;
            SyncWeekendRestModeButtons(settings.WeekendRestBadgeMode);
            AutoCloseOnFocusLostToggle.IsOn = settings.AutoCloseOnFocusLost;
            DesktopWidgetEnabledToggle.IsOn = settings.DesktopWidgetEnabled;
            DesktopWidgetLockedToggle.IsOn = settings.DesktopWidgetLocked;
            DesktopWidgetLockedToggle.IsEnabled = settings.DesktopWidgetEnabled;
            DesktopWidgetAlwaysOnTopToggle.IsOn = settings.DesktopWidgetAlwaysOnTop;
            DesktopWidgetAlwaysOnTopToggle.IsEnabled = settings.DesktopWidgetEnabled;
            DesktopWidgetClickThroughToggle.IsOn = settings.DesktopWidgetClickThrough;
            DesktopWidgetClickThroughToggle.IsEnabled = settings.DesktopWidgetEnabled;
            int widgetOpacity = Math.Clamp(settings.DesktopWidgetOpacity, 30, 100);
            DesktopWidgetOpacitySlider.Value = widgetOpacity;
            DesktopWidgetOpacitySlider.IsEnabled = settings.DesktopWidgetEnabled;
            DesktopWidgetOpacityText.Text = $"{widgetOpacity}%";
            ResetDesktopWidgetPositionButton.IsEnabled = settings.DesktopWidgetEnabled
                && (settings.DesktopWidgetX.HasValue || settings.DesktopWidgetY.HasValue);
            ThemeModeComboBox.SelectedIndex = Math.Max(0, Array.IndexOf(ThemeModeOptions, settings.ThemeMode));
            LaunchAtStartupToggle.IsOn = _startupService.IsEnabled();
            AutoCheckUpdatesToggle.IsOn = settings.AutoCheckUpdates;
            AutoSyncHolidaysToggle.IsOn = settings.AutoSyncHolidays;

            SyncSubtitleRows(settings);

            ResetButton.IsEnabled = !settings.IsDefault();
        }
        finally
        {
            _isSyncingUi = false;
        }
    }

    private void SyncSubtitleRows(AppSettings settings)
    {
        List<SubtitleItemSetting> normalized = AppSettings.NormalizeSubtitleItems(settings.SubtitleItems);
        bool sameOrder = _subtitleRows.Count == normalized.Count;
        if (sameOrder)
        {
            for (int i = 0; i < normalized.Count; i++)
            {
                if (_subtitleRows[i].Kind != normalized[i].Kind)
                {
                    sameOrder = false;
                    break;
                }
            }
        }

        if (sameOrder)
        {
            for (int i = 0; i < normalized.Count; i++)
            {
                SubtitleSettingRow row = _subtitleRows[i];
                row.IsEnabled = normalized[i].Enabled;
                row.UpdateOrder(i, normalized.Count);
                foreach (HolidayOptionRow option in row.AllHolidayOptions)
                {
                    option.IsEnabled = settings.IsHolidayEnabled(row.Kind, option.Name, option.DefaultEnabled);
                }

                row.NotifyHolidaySelectionChanged();
            }

            UpdateCustomHolidaySummaryInSubtitleRows();
            return;
        }

        _subtitleRows.Clear();
        for (int i = 0; i < normalized.Count; i++)
        {
            SubtitleKind kind = normalized[i].Kind;
            IReadOnlyList<HolidayOptionRow> holidayOptions = BuildHolidayOptions(kind, settings);
            _subtitleRows.Add(new SubtitleSettingRow(
                kind,
                normalized[i].Enabled,
                i + 1,
                normalized.Count,
                holidayOptions));
        }

        UpdateCustomHolidaySummaryInSubtitleRows();
        UpdateGlobalHolidaySearchResults();
    }

    private IReadOnlyList<HolidayOptionRow> BuildHolidayOptions(SubtitleKind kind, AppSettings settings)
    {
        List<HolidayOptionRow> options = [];
        HashSet<string> seen = new(StringComparer.Ordinal);

        switch (kind)
        {
            case SubtitleKind.LunarHoliday:
                foreach (LunarHoliday item in _resource.LunarHoliday)
                {
                    string name = item.HolidayName?.Trim() ?? string.Empty;
                    if (string.IsNullOrEmpty(name) || !seen.Add(name))
                    {
                        continue;
                    }

                    string dateHint = $"农历{item.Month}月{item.Day}日";
                    options.Add(new HolidayOptionRow(
                        kind,
                        name,
                        dateHint,
                        item.DefaultEnabled,
                        settings.IsHolidayEnabled(kind, name, item.DefaultEnabled)));
                }

                // HolidayHelper 在未命中本地配置时会从 tyme4net 补充传统节日（如除夕）
                if (seen.Add("除夕"))
                {
                    options.Add(new HolidayOptionRow(
                        kind,
                        "除夕",
                        "腊月末",
                        defaultEnabled: true,
                        settings.IsHolidayEnabled(kind, "除夕", defaultEnabled: true)));
                }
                break;

            case SubtitleKind.SolarHoliday:
                foreach (SolarHoliday item in _resource.SolarHoliday)
                {
                    string name = item.HolidayName?.Trim() ?? string.Empty;
                    if (string.IsNullOrEmpty(name) || !seen.Add(name))
                    {
                        continue;
                    }

                    string dateHint = $"{item.Month:D2}-{item.Day:D2}";
                    options.Add(new HolidayOptionRow(
                        kind,
                        name,
                        dateHint,
                        item.DefaultEnabled,
                        settings.IsHolidayEnabled(kind, name, item.DefaultEnabled)));
                }
                break;

            case SubtitleKind.WeekHoliday:
                foreach (WeekHoliday item in _resource.WeekHoliday)
                {
                    string name = item.HolidayName?.Trim() ?? string.Empty;
                    if (string.IsNullOrEmpty(name) || !seen.Add(name))
                    {
                        continue;
                    }

                    string weekdayLabel = item.WeekDay switch
                    {
                        1 => "周日",
                        2 => "周一",
                        3 => "周二",
                        4 => "周三",
                        5 => "周四",
                        6 => "周五",
                        7 => "周六",
                        _ => $"周{item.WeekDay}"
                    };
                    string dateHint = $"{item.Month}月第{item.WeekAtMonth}个{weekdayLabel}";
                    options.Add(new HolidayOptionRow(
                        kind,
                        name,
                        dateHint,
                        item.DefaultEnabled,
                        settings.IsHolidayEnabled(kind, name, item.DefaultEnabled)));
                }
                break;
        }

        return options;
    }

    private void CommitHolidayOverride(SubtitleKind kind, string holidayName, bool isEnabled)
    {
        _settingsService.Update(s =>
        {
            if (!s.HolidayOverrides.TryGetValue(kind, out Dictionary<string, bool>? categoryOverrides))
            {
                categoryOverrides = new Dictionary<string, bool>(StringComparer.Ordinal);
                s.HolidayOverrides[kind] = categoryOverrides;
            }

            categoryOverrides[holidayName] = isEnabled;
        });
    }

    private void CommitCategoryHolidayOverrides(SubtitleKind kind, IEnumerable<HolidayOptionRow> options)
    {
        _settingsService.Update(s =>
        {
            if (!s.HolidayOverrides.TryGetValue(kind, out Dictionary<string, bool>? categoryOverrides))
            {
                categoryOverrides = new Dictionary<string, bool>(StringComparer.Ordinal);
                s.HolidayOverrides[kind] = categoryOverrides;
            }

            foreach (HolidayOptionRow option in options)
            {
                categoryOverrides[option.Name] = option.IsEnabled;
            }
        });
    }

    private void RefreshSubtitleRowOrder()
    {
        for (int i = 0; i < _subtitleRows.Count; i++)
        {
            _subtitleRows[i].UpdateOrder(i, _subtitleRows.Count);
        }
    }

    private void CommitSubtitleSettings()
    {
        List<SubtitleItemSetting> nextItems = _subtitleRows
            .Select(row => new SubtitleItemSetting
            {
                Kind = row.Kind,
                Enabled = row.IsEnabled
            })
            .ToList();

        _settingsService.Update(s => s.SubtitleItems = nextItems);
    }

    private void MoveSubtitleRow(SubtitleSettingRow row, int delta)
    {
        int currentIndex = _subtitleRows.IndexOf(row);
        int targetIndex = currentIndex + delta;
        if (currentIndex < 0 || targetIndex < 0 || targetIndex >= _subtitleRows.Count)
        {
            return;
        }

        _subtitleRows.Move(currentIndex, targetIndex);
        RefreshSubtitleRowOrder();
        CommitSubtitleSettings();
    }

    private void OnSettingsNavigationSelectionChanged(
        NavigationView sender,
        NavigationViewSelectionChangedEventArgs args)
    {
        if (GeneralTabPanel is null
            || CalendarTabPanel is null
            || SubtitleTabPanel is null
            || DesktopWidgetTabPanel is null)
        {
            return;
        }

        GeneralTabPanel.Visibility = ReferenceEquals(args.SelectedItem, GeneralNavItem)
            ? Visibility.Visible
            : Visibility.Collapsed;
        CalendarTabPanel.Visibility = ReferenceEquals(args.SelectedItem, CalendarNavItem)
            ? Visibility.Visible
            : Visibility.Collapsed;
        SubtitleTabPanel.Visibility = ReferenceEquals(args.SelectedItem, SubtitleNavItem)
            ? Visibility.Visible
            : Visibility.Collapsed;
        DesktopWidgetTabPanel.Visibility = ReferenceEquals(args.SelectedItem, DesktopWidgetNavItem)
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void OnGlobalHolidaySearchTextChanged(object sender, TextChangedEventArgs e)
    {
        UpdateGlobalHolidaySearchResults();
    }

    private void OnClearGlobalHolidaySearchClick(object sender, RoutedEventArgs e)
    {
        GlobalHolidaySearchBox.Text = string.Empty;
    }

    private void UpdateGlobalHolidaySearchResults()
    {
        if (GlobalHolidaySearchBox is null
            || SubtitleListView is null
            || ClearGlobalSearchButton is null
            || GlobalHolidaySearchCountText is null)
        {
            return;
        }

        string keyword = GlobalHolidaySearchBox.Text.Trim();
        bool hasQuery = !string.IsNullOrEmpty(keyword);

        ClearGlobalSearchButton.Visibility = hasQuery ? Visibility.Visible : Visibility.Collapsed;
        GlobalHolidaySearchCountText.Visibility = hasQuery ? Visibility.Visible : Visibility.Collapsed;

        if (!hasQuery)
        {
            foreach (SubtitleSettingRow row in _subtitleRows)
            {
                if (row.HasHolidayOptions)
                {
                    row.SearchText = string.Empty;
                }

                if (_preSearchExpandedKinds is not null)
                {
                    row.IsExpanded = _preSearchExpandedKinds.Contains(row.Kind);
                }
            }

            _preSearchExpandedKinds = null;
            return;
        }

        _preSearchExpandedKinds ??= _subtitleRows
            .Where(row => row.IsExpanded)
            .Select(row => row.Kind)
            .ToHashSet();

        SubtitleSettingRow? firstMatchedRow = null;
        int totalMatches = 0;

        foreach (SubtitleSettingRow row in _subtitleRows)
        {
            if (!row.HasHolidayOptions)
            {
                row.IsExpanded = false;
                continue;
            }

            row.SearchText = keyword;
            int matchCount = row.FilteredHolidayOptions.Count;
            bool hasMatch = matchCount > 0;
            row.IsExpanded = hasMatch;

            if (hasMatch)
            {
                totalMatches += matchCount;
                firstMatchedRow ??= row;
            }
        }

        GlobalHolidaySearchCountText.Text = totalMatches > 0
            ? $"已展开匹配分类，共找到 {totalMatches} 个节日"
            : $"未找到与“{keyword}”匹配的节日";

        if (firstMatchedRow is not null)
        {
            SubtitleListView.UpdateLayout();
            if (SubtitleListView.ContainerFromItem(firstMatchedRow) is UIElement container)
            {
                container.StartBringIntoView(new BringIntoViewOptions
                {
                    AnimationDesired = true,
                    VerticalAlignmentRatio = 0.0
                });
            }
        }
    }

    private void OnToggleHolidayExpandClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: SubtitleSettingRow row } || !row.HasHolidayOptions)
        {
            return;
        }

        row.IsExpanded = !row.IsExpanded;
    }

    private void OnHolidayOptionCheckBoxClick(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi || sender is not CheckBox { Tag: HolidayOptionRow option } checkBox)
        {
            return;
        }

        option.IsEnabled = checkBox.IsChecked == true;
        SubtitleSettingRow? parentRow = _subtitleRows.FirstOrDefault(r => r.Kind == option.CategoryKind);
        parentRow?.NotifyHolidaySelectionChanged();
        CommitHolidayOverride(option.CategoryKind, option.Name, option.IsEnabled);
    }

    private void OnSelectAllHolidaysClick(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi || sender is not FrameworkElement { Tag: SubtitleSettingRow row })
        {
            return;
        }

        foreach (HolidayOptionRow option in row.AllHolidayOptions)
        {
            option.IsEnabled = true;
        }

        row.NotifyHolidaySelectionChanged();
        CommitCategoryHolidayOverrides(row.Kind, row.AllHolidayOptions);
    }

    private void OnClearAllHolidaysClick(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi || sender is not FrameworkElement { Tag: SubtitleSettingRow row })
        {
            return;
        }

        foreach (HolidayOptionRow option in row.AllHolidayOptions)
        {
            option.IsEnabled = false;
        }

        row.NotifyHolidaySelectionChanged();
        CommitCategoryHolidayOverrides(row.Kind, row.AllHolidayOptions);
    }

    private void OnSubtitleCheckBoxClick(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi || sender is not CheckBox { Tag: SubtitleSettingRow row } checkBox)
        {
            return;
        }

        row.IsEnabled = checkBox.IsChecked == true;
        CommitSubtitleSettings();
    }

    private void OnMoveSubtitleUpClick(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi || sender is not FrameworkElement { Tag: SubtitleSettingRow row })
        {
            return;
        }

        MoveSubtitleRow(row, -1);
    }

    private void OnMoveSubtitleDownClick(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi || sender is not FrameworkElement { Tag: SubtitleSettingRow row })
        {
            return;
        }

        MoveSubtitleRow(row, 1);
    }

    private void OnSubtitleDragItemsCompleted(ListViewBase sender, DragItemsCompletedEventArgs args)
    {
        if (_isSyncingUi)
        {
            return;
        }

        RefreshSubtitleRowOrder();
        CommitSubtitleSettings();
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

    private void SyncWeekendRestModeButtons(WeekendRestBadgeMode mode)
    {
        WeekendRestNoneButton.IsChecked = mode == WeekendRestBadgeMode.None;
        WeekendRestSaturdayButton.IsChecked = mode == WeekendRestBadgeMode.Saturday;
        WeekendRestSundayButton.IsChecked = mode == WeekendRestBadgeMode.Sunday;
        WeekendRestAlternateButton.IsChecked = mode == WeekendRestBadgeMode.AlternateWeeks;
    }

    private void OnShowHolidayAdjustmentsToggled(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi)
        {
            return;
        }

        bool isOn = ShowHolidayAdjustmentsToggle.IsOn;
        _settingsService.Update(s => s.ShowHolidayAdjustments = isOn);
    }

    private void OnWeekendRestModeButtonClick(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi || sender is not ToggleButton { Tag: string tag }
            || !Enum.TryParse(tag, ignoreCase: true, out WeekendRestBadgeMode mode))
        {
            return;
        }

        SyncWeekendRestModeButtons(mode);
        _settingsService.Update(s => s.WeekendRestBadgeMode = mode);
    }

    private void OnAutoCloseOnFocusLostToggled(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi)
        {
            return;
        }

        bool isOn = AutoCloseOnFocusLostToggle.IsOn;
        _settingsService.Update(s => s.AutoCloseOnFocusLost = isOn);
    }

    private void OnDesktopWidgetEnabledToggled(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi)
        {
            return;
        }

        bool isOn = DesktopWidgetEnabledToggle.IsOn;
        _settingsService.Update(s => s.DesktopWidgetEnabled = isOn);
    }

    private void OnDesktopWidgetLockedToggled(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi)
        {
            return;
        }

        bool isOn = DesktopWidgetLockedToggle.IsOn;
        _settingsService.Update(s => s.DesktopWidgetLocked = isOn);
    }

    private void OnDesktopWidgetAlwaysOnTopToggled(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi)
        {
            return;
        }

        bool isOn = DesktopWidgetAlwaysOnTopToggle.IsOn;
        _settingsService.Update(s => s.DesktopWidgetAlwaysOnTop = isOn);
    }

    private void OnDesktopWidgetClickThroughToggled(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi)
        {
            return;
        }

        bool isOn = DesktopWidgetClickThroughToggle.IsOn;
        _settingsService.Update(s => s.DesktopWidgetClickThrough = isOn);
    }

    private void OnDesktopWidgetOpacityValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_isSyncingUi || DesktopWidgetOpacityText is null)
        {
            return;
        }

        int opacity = Math.Clamp((int)Math.Round(e.NewValue), 30, 100);
        DesktopWidgetOpacityText.Text = $"{opacity}%";
        _settingsService.Update(s => s.DesktopWidgetOpacity = opacity);
    }

    private void OnResetDesktopWidgetPositionClick(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi)
        {
            return;
        }

        _settingsService.Update(s =>
        {
            s.DesktopWidgetX = null;
            s.DesktopWidgetY = null;
        });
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

    private void OnLaunchAtStartupToggled(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi)
        {
            return;
        }

        bool desired = LaunchAtStartupToggle.IsOn;
        if (!_startupService.TrySetEnabled(desired))
        {
            _isSyncingUi = true;
            try
            {
                LaunchAtStartupToggle.IsOn = _startupService.IsEnabled();
            }
            finally
            {
                _isSyncingUi = false;
            }
        }
    }

    private void OnAutoCheckUpdatesToggled(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi)
        {
            return;
        }

        bool isOn = AutoCheckUpdatesToggle.IsOn;
        _settingsService.Update(s => s.AutoCheckUpdates = isOn);
    }

    private void OnAutoSyncHolidaysToggled(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi)
        {
            return;
        }

        bool isOn = AutoSyncHolidaysToggle.IsOn;
        _settingsService.Update(s => s.AutoSyncHolidays = isOn);
    }

    private void InitializeHolidaySyncSection()
    {
        if (_holidaySyncService.LastResult is { } cachedResult)
        {
            ApplyHolidaySyncResult(cachedResult);
            return;
        }

        HolidaySyncStatusText.Text = FormatIdleHolidaySyncStatus();
    }

    private void OnHolidaySyncStateChanged(HolidaySyncResult result)
    {
        if (_isClosed)
        {
            return;
        }

        DispatcherQueue.TryEnqueue(() =>
        {
            if (_isClosed || _isHolidaySyncBusy)
            {
                return;
            }

            ApplyHolidaySyncResult(result);
        });
    }

    private void ApplyHolidaySyncResult(HolidaySyncResult result)
    {
        string rangeText = FormatYearRange(result.MinYear, result.MaxYear);
        string checkedText = result.CheckedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm");

        HolidaySyncStatusText.Text = result.Status == HolidaySyncStatus.Updated
            ? $"已更新至最新配置（{rangeText}，同步于 {checkedText}）"
            : $"已是最新配置（{rangeText}，检查于 {checkedText}）";
        HolidaySyncButton.Content = "立即同步";
        HolidaySyncButton.IsEnabled = true;
    }

    private string FormatIdleHolidaySyncStatus()
    {
        (int? minYear, int? maxYear) = _resource.GetHolidayYearRange();
        string rangeText = FormatYearRange(minYear, maxYear);

        if (_holidaySyncService.LastCheckedUtc is { } lastChecked)
        {
            string checkedText = lastChecked.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
            return $"当前覆盖 {rangeText}（上次检查：{checkedText}）";
        }

        return $"当前覆盖 {rangeText}（尚未从远程同步）";
    }

    private static string FormatYearRange(int? minYear, int? maxYear) =>
        minYear.HasValue && maxYear.HasValue
            ? $"{minYear.Value}–{maxYear.Value} 年"
            : "暂无年份数据";

    private async void OnHolidaySyncButtonClick(object sender, RoutedEventArgs e)
    {
        if (_isHolidaySyncBusy)
        {
            return;
        }

        _isHolidaySyncBusy = true;
        _holidaySyncCts?.Cancel();
        _holidaySyncCts?.Dispose();
        _holidaySyncCts = new CancellationTokenSource();
        CancellationToken token = _holidaySyncCts.Token;

        HolidaySyncButton.IsEnabled = false;
        HolidaySyncButton.Content = "同步中...";
        HolidaySyncProgressBar.Visibility = Visibility.Visible;
        HolidaySyncStatusText.Text = "正在从 GitHub 同步 holiday.json 与 workday.json...";

        try
        {
            HolidaySyncResult result = await _holidaySyncService.SyncAsync(token);
            if (_isClosed)
            {
                return;
            }

            ApplyHolidaySyncResult(result);
        }
        catch (OperationCanceledException)
        {
            if (!_isClosed)
            {
                HolidaySyncStatusText.Text = FormatIdleHolidaySyncStatus();
                HolidaySyncButton.Content = "立即同步";
            }
        }
        catch (Exception ex)
        {
            if (!_isClosed)
            {
                HolidaySyncStatusText.Text = $"同步失败：{FormatNetworkError(ex)}（已保留当前本地配置）";
                HolidaySyncButton.Content = "重试同步";
            }
        }
        finally
        {
            _isHolidaySyncBusy = false;
            if (!_isClosed)
            {
                HolidaySyncProgressBar.Visibility = Visibility.Collapsed;
                HolidaySyncButton.IsEnabled = true;
            }
        }
    }

    private void InitializeUpdateSection()
    {
        string modeLabel = _updateService.InstallMode == AppInstallMode.Installed ? "安装版" : "便携版";
        AppVersionTitleText.Text = $"中华农历 v{_updateService.CurrentVersion}（{modeLabel} · {_updateService.RuntimeId}）";

        if (_updateService.LatestCheckResult is { } cached)
        {
            ApplyUpdateInfo(cached);
        }
    }

    private void OnUpdateStateChanged(AppUpdateInfo? info)
    {
        if (_isClosed || info is null)
        {
            return;
        }

        DispatcherQueue.TryEnqueue(() =>
        {
            if (_isClosed || _isUpdateBusy)
            {
                return;
            }

            ApplyUpdateInfo(info);
        });
    }

    private void ApplyUpdateInfo(AppUpdateInfo info)
    {
        if (info.IsUpdateAvailable)
        {
            _pendingUpdate = info;
            if (info.TargetAsset is not null)
            {
                UpdateStatusText.Text = info.InstallMode == AppInstallMode.Installed
                    ? $"发现新版本 v{info.LatestVersion}，可一键下载并静默升级"
                    : $"发现新版本 v{info.LatestVersion}，可下载便携版压缩包";
                UpdateActionButton.Content = info.InstallMode == AppInstallMode.Installed
                    ? "下载并更新"
                    : "下载便携版";
            }
            else
            {
                UpdateStatusText.Text = $"发现新版本 v{info.LatestVersion}，当前架构（{info.RuntimeId}）暂无直链资产，请前往发布页下载";
                UpdateActionButton.Content = "重新检查";
            }

            UpdateActionButton.IsEnabled = true;
            if (!string.IsNullOrWhiteSpace(info.Notes))
            {
                UpdateNotesText.Text = info.Notes;
                UpdateNotesContainer.Visibility = Visibility.Visible;
            }
            else
            {
                UpdateNotesContainer.Visibility = Visibility.Collapsed;
            }

            return;
        }

        _pendingUpdate = null;
        UpdateStatusText.Text = $"已是最新版本（v{info.LatestVersion}）";
        UpdateActionButton.Content = "检查更新";
        UpdateActionButton.IsEnabled = true;
        UpdateNotesContainer.Visibility = Visibility.Collapsed;
    }

    private async void OnUpdateActionButtonClick(object sender, RoutedEventArgs e)
    {
        if (_isDownloadingUpdate)
        {
            _updateOperationCts?.Cancel();
            return;
        }

        if (_isUpdateBusy)
        {
            return;
        }

        if (_pendingUpdate is { IsUpdateAvailable: true, TargetAsset: not null } updateToInstall)
        {
            await DownloadAndApplyUpdateAsync(updateToInstall);
            return;
        }

        await CheckForUpdatesInteractiveAsync();
    }

    private async Task CheckForUpdatesInteractiveAsync()
    {
        _isUpdateBusy = true;
        _updateOperationCts?.Cancel();
        _updateOperationCts?.Dispose();
        _updateOperationCts = new CancellationTokenSource();
        CancellationToken token = _updateOperationCts.Token;

        UpdateActionButton.IsEnabled = false;
        UpdateActionButton.Content = "检查中...";
        UpdateProgressBar.IsIndeterminate = true;
        UpdateProgressBar.Visibility = Visibility.Visible;
        UpdateStatusText.Text = "正在从 GitHub Release 获取最新版本信息...";

        try
        {
            AppUpdateInfo info = await _updateService.CheckForUpdatesAsync(token);
            if (_isClosed)
            {
                return;
            }

            ApplyUpdateInfo(info);
        }
        catch (OperationCanceledException)
        {
            if (!_isClosed)
            {
                UpdateStatusText.Text = "已取消检查更新";
                UpdateActionButton.Content = "检查更新";
                UpdateActionButton.IsEnabled = true;
            }
        }
        catch (Exception ex)
        {
            if (!_isClosed)
            {
                UpdateStatusText.Text = $"检查更新失败：{FormatNetworkError(ex)}（可点击“发布页”手动查看）";
                UpdateActionButton.Content = "重试检查";
                UpdateActionButton.IsEnabled = true;
            }
        }
        finally
        {
            _isUpdateBusy = false;
            if (!_isClosed)
            {
                UpdateProgressBar.Visibility = Visibility.Collapsed;
                UpdateProgressBar.IsIndeterminate = false;
            }
        }
    }

    private async Task DownloadAndApplyUpdateAsync(AppUpdateInfo updateInfo)
    {
        UpdateAssetInfo asset = updateInfo.TargetAsset!;

        _isUpdateBusy = true;
        _isDownloadingUpdate = true;
        _updateOperationCts?.Cancel();
        _updateOperationCts?.Dispose();
        _updateOperationCts = new CancellationTokenSource();
        CancellationToken token = _updateOperationCts.Token;

        UpdateActionButton.IsEnabled = true;
        UpdateActionButton.Content = "取消";
        UpdateProgressBar.IsIndeterminate = false;
        UpdateProgressBar.Value = 0;
        UpdateProgressBar.Visibility = Visibility.Visible;
        UpdateStatusText.Text = $"正在下载 v{updateInfo.LatestVersion}...";

        Progress<UpdateDownloadProgress> progress = new(report =>
        {
            if (_isClosed)
            {
                return;
            }

            if (report.IsVerifying)
            {
                UpdateProgressBar.IsIndeterminate = true;
                UpdateStatusText.Text = "下载完成，正在校验 SHA256...";
                return;
            }

            if (report.Percentage is double pct)
            {
                UpdateProgressBar.IsIndeterminate = false;
                UpdateProgressBar.Value = pct;
                UpdateStatusText.Text = $"正在下载 v{updateInfo.LatestVersion}（{pct:F0}% · {FormatSize(report.BytesReceived)} / {FormatSize(report.TotalBytes!.Value)}）";
            }
            else
            {
                UpdateProgressBar.IsIndeterminate = true;
                UpdateStatusText.Text = $"正在下载 v{updateInfo.LatestVersion}（已下载 {FormatSize(report.BytesReceived)}）";
            }
        });

        try
        {
            string downloadedPath = await _updateService.DownloadAssetAsync(asset, progress, token);
            if (_isClosed)
            {
                return;
            }

            if (updateInfo.InstallMode == AppInstallMode.Installed)
            {
                UpdateStatusText.Text = "校验通过，正在启动安装程序...";
                _updateService.LaunchInstallerAndExit(downloadedPath, _startupService.IsEnabled(), _requestAppExit);
            }
            else
            {
                UpdateService.RevealFileInExplorer(downloadedPath);
                UpdateStatusText.Text = $"便携版已下载并校验通过：{Path.GetFileName(downloadedPath)}，请在打开的文件夹中解压覆盖";
                UpdateActionButton.Content = "重新下载";
            }
        }
        catch (OperationCanceledException)
        {
            if (!_isClosed)
            {
                ApplyUpdateInfo(updateInfo);
                UpdateStatusText.Text = $"已取消下载 v{updateInfo.LatestVersion}";
            }
        }
        catch (Exception ex)
        {
            if (!_isClosed)
            {
                UpdateStatusText.Text = $"更新失败：{FormatNetworkError(ex)}（可点击“发布页”手动下载）";
                UpdateActionButton.Content = updateInfo.InstallMode == AppInstallMode.Installed
                    ? "重试更新"
                    : "重试下载";
            }
        }
        finally
        {
            _isDownloadingUpdate = false;
            _isUpdateBusy = false;
            if (!_isClosed)
            {
                UpdateProgressBar.Visibility = Visibility.Collapsed;
                UpdateProgressBar.IsIndeterminate = false;
                UpdateActionButton.IsEnabled = true;
            }
        }
    }

    private void OnOpenReleasePageClick(object sender, RoutedEventArgs e)
    {
        string targetUrl = _pendingUpdate?.ReleaseUrl
            ?? _updateService.LatestCheckResult?.ReleaseUrl
            ?? UpdateService.ReleasesPageUrl;
        UpdateService.OpenUrlInBrowser(targetUrl);
    }

    private static string FormatNetworkError(Exception ex) => ex switch
    {
        HttpRequestException httpEx => $"网络请求异常（{httpEx.Message}）",
        TaskCanceledException => "请求超时，当前网络访问 GitHub 较慢",
        _ => ex.Message
    };

    private static string FormatSize(long bytes)
    {
        const double mb = 1024 * 1024;
        if (bytes >= mb)
        {
            return $"{bytes / mb:F1} MB";
        }

        const double kb = 1024;
        return bytes >= kb ? $"{bytes / kb:F0} KB" : $"{bytes} B";
    }

    private void OnResetButtonClick(object sender, RoutedEventArgs e)
    {
        _settingsService.ResetToDefaults();
    }

    private void OnCustomHolidayRulesChanged()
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

            SyncCustomHolidayRows();
        });
    }

    private void SyncCustomHolidayRows()
    {
        IReadOnlyList<CustomHolidayRule> rules = _customHolidayService.Current;
        _customHolidayRows.Clear();
        foreach (CustomHolidayRule rule in rules)
        {
            _customHolidayRows.Add(new CustomHolidayRuleRow(rule));
        }

        bool hasRules = _customHolidayRows.Count > 0;
        CustomHolidayEmptyState.Visibility = hasRules ? Visibility.Collapsed : Visibility.Visible;
        CustomHolidayListRepeater.Visibility = hasRules ? Visibility.Visible : Visibility.Collapsed;
        UpdateCustomHolidaySummaryInSubtitleRows();
    }

    private void UpdateCustomHolidaySummaryInSubtitleRows()
    {
        SubtitleSettingRow? customRow = _subtitleRows.FirstOrDefault(r => r.Kind == SubtitleKind.CustomHoliday);
        if (customRow is null)
        {
            return;
        }

        int enabledCount = _customHolidayRows.Count(r => r.IsEnabled);
        customRow.UpdateCustomRuleSummary(enabledCount, _customHolidayRows.Count);
    }

    private async void OnAddCustomHolidayClick(object sender, RoutedEventArgs e)
    {
        await ShowCustomHolidayDialogAsync(existingRule: null);
    }

    private async void OnEditCustomHolidayClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: CustomHolidayRuleRow row })
        {
            return;
        }

        await ShowCustomHolidayDialogAsync(existingRule: row.Rule);
    }

    private void OnCustomHolidayCheckBoxClick(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi || sender is not CheckBox { Tag: CustomHolidayRuleRow row } checkBox)
        {
            return;
        }

        bool isEnabled = checkBox.IsChecked == true;
        row.IsEnabled = isEnabled;
        UpdateCustomHolidaySummaryInSubtitleRows();
        _customHolidayService.SetEnabled(row.Id, isEnabled);
    }

    private async void OnDeleteCustomHolidayClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: CustomHolidayRuleRow row } || RootGrid.XamlRoot is null)
        {
            return;
        }

        ContentDialog confirmDialog = new()
        {
            XamlRoot = RootGrid.XamlRoot,
            RequestedTheme = RootGrid.RequestedTheme,
            Title = "删除自定义节日",
            Content = $"确定删除“{row.Name}”（{row.DateHint}）吗？",
            PrimaryButtonText = "删除",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close
        };

        ContentDialogResult result = await confirmDialog.ShowAsync();
        if (result == ContentDialogResult.Primary)
        {
            _customHolidayService.Delete(row.Id);
        }
    }

    private async Task ShowCustomHolidayDialogAsync(CustomHolidayRule? existingRule)
    {
        if (RootGrid.XamlRoot is null)
        {
            return;
        }

        bool isEdit = existingRule is not null;
        CustomHolidayCalendarType initialType = existingRule?.CalendarType ?? CustomHolidayCalendarType.Solar;
        int initialMonth = existingRule?.Month ?? 1;
        int initialDay = existingRule?.Day ?? 1;

        TextBox nameBox = new()
        {
            Header = "名称",
            PlaceholderText = "例如：结婚纪念日、生日",
            MaxLength = 20,
            Text = existingRule?.Name ?? string.Empty
        };

        ComboBox calendarTypeBox = new()
        {
            Header = "历法",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = new[] { "公历", "农历" },
            SelectedIndex = initialType == CustomHolidayCalendarType.Lunar ? 1 : 0
        };

        ComboBox monthBox = new()
        {
            Header = "月份",
            HorizontalAlignment = HorizontalAlignment.Stretch
        };

        ComboBox dayBox = new()
        {
            Header = "日期",
            HorizontalAlignment = HorizontalAlignment.Stretch
        };

        CheckBox includeLeapMonthCheckBox = new()
        {
            Content = "农历闰月也显示",
            IsChecked = existingRule?.IncludeLeapMonth ?? false,
            Visibility = initialType == CustomHolidayCalendarType.Lunar ? Visibility.Visible : Visibility.Collapsed
        };

        TextBlock errorText = new()
        {
            FontSize = 12,
            Foreground = new SolidColorBrush(Microsoft.UI.Colors.IndianRed),
            Visibility = Visibility.Collapsed
        };

        bool isUpdatingPickers = false;

        CustomHolidayCalendarType GetSelectedCalendarType() =>
            calendarTypeBox.SelectedIndex == 1
                ? CustomHolidayCalendarType.Lunar
                : CustomHolidayCalendarType.Solar;

        void PopulateMonthAndDayOptions(int targetMonth, int targetDay)
        {
            isUpdatingPickers = true;
            try
            {
                CustomHolidayCalendarType type = GetSelectedCalendarType();
                List<string> monthItems = new(12);
                for (int m = 1; m <= 12; m++)
                {
                    monthItems.Add(type == CustomHolidayCalendarType.Lunar
                        ? CustomHolidayRule.GetLunarMonthName(m)
                        : $"{m}月");
                }

                monthBox.ItemsSource = monthItems;
                int clampedMonth = Math.Clamp(targetMonth, 1, 12);
                monthBox.SelectedIndex = clampedMonth - 1;

                PopulateDayOptions(type, clampedMonth, targetDay);
                includeLeapMonthCheckBox.Visibility = type == CustomHolidayCalendarType.Lunar
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
            finally
            {
                isUpdatingPickers = false;
            }
        }

        void PopulateDayOptions(CustomHolidayCalendarType type, int month, int targetDay)
        {
            int maxDay = type == CustomHolidayCalendarType.Lunar
                ? 30
                : DateTime.DaysInMonth(2024, Math.Clamp(month, 1, 12));

            List<string> dayItems = new(maxDay);
            for (int d = 1; d <= maxDay; d++)
            {
                dayItems.Add(type == CustomHolidayCalendarType.Lunar
                    ? CustomHolidayRule.GetLunarDayName(d)
                    : $"{d}日");
            }

            dayBox.ItemsSource = dayItems;
            int clampedDay = Math.Clamp(targetDay, 1, maxDay);
            dayBox.SelectedIndex = clampedDay - 1;
        }

        PopulateMonthAndDayOptions(initialMonth, initialDay);

        calendarTypeBox.SelectionChanged += (_, _) =>
        {
            if (isUpdatingPickers)
            {
                return;
            }

            int currentMonth = Math.Clamp(monthBox.SelectedIndex + 1, 1, 12);
            int currentDay = Math.Max(1, dayBox.SelectedIndex + 1);
            PopulateMonthAndDayOptions(currentMonth, currentDay);
        };

        monthBox.SelectionChanged += (_, _) =>
        {
            if (isUpdatingPickers)
            {
                return;
            }

            CustomHolidayCalendarType type = GetSelectedCalendarType();
            if (type != CustomHolidayCalendarType.Solar)
            {
                return;
            }

            isUpdatingPickers = true;
            try
            {
                int selectedMonth = Math.Clamp(monthBox.SelectedIndex + 1, 1, 12);
                int currentDay = Math.Max(1, dayBox.SelectedIndex + 1);
                PopulateDayOptions(type, selectedMonth, currentDay);
            }
            finally
            {
                isUpdatingPickers = false;
            }
        };

        Grid dateRow = new() { ColumnSpacing = 12 };
        dateRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        dateRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(monthBox, 0);
        Grid.SetColumn(dayBox, 1);
        dateRow.Children.Add(monthBox);
        dateRow.Children.Add(dayBox);

        StackPanel panel = new() { Spacing = 12, MinWidth = 320 };
        panel.Children.Add(nameBox);
        panel.Children.Add(calendarTypeBox);
        panel.Children.Add(dateRow);
        panel.Children.Add(includeLeapMonthCheckBox);
        panel.Children.Add(errorText);

        ContentDialog dialog = new()
        {
            XamlRoot = RootGrid.XamlRoot,
            RequestedTheme = RootGrid.RequestedTheme,
            Title = isEdit ? "编辑自定义节日" : "添加自定义节日",
            Content = panel,
            PrimaryButtonText = isEdit ? "保存" : "添加",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Primary
        };

        CustomHolidayRule? resultRule = null;
        dialog.PrimaryButtonClick += (_, args) =>
        {
            string trimmedName = nameBox.Text.Trim();
            if (string.IsNullOrEmpty(trimmedName))
            {
                errorText.Text = "请输入节日名称";
                errorText.Visibility = Visibility.Visible;
                args.Cancel = true;
                return;
            }

            CustomHolidayCalendarType type = GetSelectedCalendarType();
            int month = Math.Clamp(monthBox.SelectedIndex + 1, 1, 12);
            int day = Math.Max(1, dayBox.SelectedIndex + 1);
            if (!CustomHolidayRule.IsValidDate(type, month, day))
            {
                errorText.Text = "请选择有效的月份和日期";
                errorText.Visibility = Visibility.Visible;
                args.Cancel = true;
                return;
            }

            resultRule = new CustomHolidayRule
            {
                Id = existingRule?.Id ?? Guid.NewGuid().ToString("N"),
                Name = trimmedName,
                CalendarType = type,
                Month = month,
                Day = day,
                Enabled = existingRule?.Enabled ?? true,
                IncludeLeapMonth = type == CustomHolidayCalendarType.Lunar && includeLeapMonthCheckBox.IsChecked == true
            };
        };

        ContentDialogResult dialogResult = await dialog.ShowAsync();
        if (dialogResult == ContentDialogResult.Primary && resultRule is not null)
        {
            if (isEdit)
            {
                _customHolidayService.Update(resultRule);
            }
            else
            {
                _customHolidayService.Add(resultRule);
            }
        }
    }

    private void OnWindowClosed(object sender, WindowEventArgs args)
    {
        _isClosed = true;
        _updateOperationCts?.Cancel();
        _updateOperationCts?.Dispose();
        _updateOperationCts = null;
        _holidaySyncCts?.Cancel();
        _holidaySyncCts?.Dispose();
        _holidaySyncCts = null;
        _settingsService.SettingsChanged -= OnSettingsChanged;
        _customHolidayService.RulesChanged -= OnCustomHolidayRulesChanged;
        _updateService.UpdateStateChanged -= OnUpdateStateChanged;
        _holidaySyncService.SyncStateChanged -= OnHolidaySyncStateChanged;
        Closed -= OnWindowClosed;
    }
}
