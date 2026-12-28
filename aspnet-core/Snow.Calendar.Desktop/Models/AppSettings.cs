using Microsoft.UI.Xaml;

namespace Snow.Calendar.Desktop.Models;

public enum WeekStartDay
{
    Monday,
    Sunday
}

public enum AppThemeMode
{
    System,
    Light,
    Dark
}

/// <summary>
/// 周末「休」字角标显示模式。
/// </summary>
public enum WeekendRestBadgeMode
{
    None,
    Saturday,
    Sunday,
    AlternateWeeks
}

/// <summary>
/// 日期单元下方单行副标题的内容类别。
/// </summary>
public enum SubtitleKind
{
    SolarTerm,
    LunarHoliday,
    SolarHoliday,
    WeekHoliday,
    LunarDate,
    CustomHoliday
}

/// <summary>
/// 单条副标题显示开关与优先级项（在列表中的顺序即显示优先级）。
/// </summary>
public sealed class SubtitleItemSetting
{
    public SubtitleKind Kind { get; set; }

    public bool Enabled { get; set; } = true;

    public SubtitleItemSetting Clone() => new()
    {
        Kind = Kind,
        Enabled = Enabled
    };

    public bool ValueEquals(SubtitleItemSetting? other) =>
        other is not null
        && Kind == other.Kind
        && Enabled == other.Enabled;
}

/// <summary>
/// 桌面端用户偏好设置模型。
/// </summary>
public sealed class AppSettings
{
    public static readonly SubtitleKind[] DefaultSubtitleOrder =
    [
        SubtitleKind.CustomHoliday,
        SubtitleKind.SolarTerm,
        SubtitleKind.LunarHoliday,
        SubtitleKind.SolarHoliday,
        SubtitleKind.WeekHoliday,
        SubtitleKind.LunarDate
    ];

    public WeekStartDay FirstDayOfWeek { get; set; } = WeekStartDay.Monday;

    public bool ShowAdjacentMonthDays { get; set; } = true;

    public bool ShowHolidayAdjustments { get; set; } = true;

    public bool ShowWeekNumbers { get; set; }

    public WeekendRestBadgeMode WeekendRestBadgeMode { get; set; } = WeekendRestBadgeMode.None;

    public bool AutoCloseOnFocusLost { get; set; } = true;

    public bool AutoCheckUpdates { get; set; } = true;

    public bool AutoSyncHolidays { get; set; } = true;

    public bool IsDayDetailExpanded { get; set; } = true;

    public AppThemeMode ThemeMode { get; set; } = AppThemeMode.System;

    public bool DesktopWidgetEnabled { get; set; } = true;

    public bool DesktopWidgetLocked { get; set; }

    public bool DesktopWidgetAlwaysOnTop { get; set; }

    public bool DesktopWidgetClickThrough { get; set; }

    public int DesktopWidgetOpacity { get; set; } = 90;

    public int? DesktopWidgetX { get; set; }

    public int? DesktopWidgetY { get; set; }

    public List<SubtitleItemSetting> SubtitleItems { get; set; } = CreateDefaultSubtitleItems();

    /// <summary>
    /// 按副标题类别记录用户手动操作过的节日显隐覆盖（true = 强制显示，false = 强制隐藏）；
    /// 未记录的节日自动跟随系统默认配置（DefaultEnabled）。
    /// </summary>
    public Dictionary<SubtitleKind, Dictionary<string, bool>> HolidayOverrides { get; set; } = [];

    public static AppSettings CreateDefault() => new();

    public static List<SubtitleItemSetting> CreateDefaultSubtitleItems() =>
        DefaultSubtitleOrder
            .Select(kind => new SubtitleItemSetting { Kind = kind, Enabled = true })
            .ToList();

    public static List<SubtitleItemSetting> NormalizeSubtitleItems(IEnumerable<SubtitleItemSetting>? items)
    {
        List<SubtitleItemSetting> normalized = new(DefaultSubtitleOrder.Length);
        HashSet<SubtitleKind> seen = [];

        if (items is not null)
        {
            foreach (SubtitleItemSetting? item in items)
            {
                if (item is null || !Enum.IsDefined(item.Kind) || !seen.Add(item.Kind))
                {
                    continue;
                }

                normalized.Add(new SubtitleItemSetting
                {
                    Kind = item.Kind,
                    Enabled = item.Enabled
                });
            }
        }

        foreach (SubtitleKind defaultKind in DefaultSubtitleOrder)
        {
            if (seen.Add(defaultKind))
            {
                SubtitleItemSetting missingItem = new()
                {
                    Kind = defaultKind,
                    Enabled = true
                };

                // 升级旧配置时，将新增的「自定义节日」默认插入最高优先级，避免被农历日期完全遮挡。
                if (defaultKind == SubtitleKind.CustomHoliday)
                {
                    normalized.Insert(0, missingItem);
                }
                else
                {
                    normalized.Add(missingItem);
                }
            }
        }

        return normalized;
    }

    public static Dictionary<SubtitleKind, Dictionary<string, bool>> NormalizeHolidayOverrides(
        IDictionary<SubtitleKind, Dictionary<string, bool>>? source)
    {
        Dictionary<SubtitleKind, Dictionary<string, bool>> normalized = [];
        if (source is null)
        {
            return normalized;
        }

        foreach ((SubtitleKind kind, Dictionary<string, bool>? entries) in source)
        {
            if (!Enum.IsDefined(kind) || entries is null || entries.Count == 0)
            {
                continue;
            }

            Dictionary<string, bool> cleaned = new(StringComparer.Ordinal);
            foreach ((string rawName, bool enabled) in entries.OrderBy(pair => pair.Key?.Trim(), StringComparer.Ordinal))
            {
                if (string.IsNullOrWhiteSpace(rawName))
                {
                    continue;
                }

                cleaned[rawName.Trim()] = enabled;
            }

            if (cleaned.Count > 0)
            {
                normalized[kind] = cleaned;
            }
        }

        return normalized;
    }

    public static bool AreHolidayOverridesEqual(
        IDictionary<SubtitleKind, Dictionary<string, bool>>? left,
        IDictionary<SubtitleKind, Dictionary<string, bool>>? right)
    {
        Dictionary<SubtitleKind, Dictionary<string, bool>> leftNormalized = NormalizeHolidayOverrides(left);
        Dictionary<SubtitleKind, Dictionary<string, bool>> rightNormalized = NormalizeHolidayOverrides(right);
        if (leftNormalized.Count != rightNormalized.Count)
        {
            return false;
        }

        foreach ((SubtitleKind kind, Dictionary<string, bool> leftEntries) in leftNormalized)
        {
            if (!rightNormalized.TryGetValue(kind, out Dictionary<string, bool>? rightEntries)
                || leftEntries.Count != rightEntries.Count)
            {
                return false;
            }

            foreach ((string name, bool leftEnabled) in leftEntries)
            {
                if (!rightEntries.TryGetValue(name, out bool rightEnabled) || leftEnabled != rightEnabled)
                {
                    return false;
                }
            }
        }

        return true;
    }

    public bool IsHolidayEnabled(SubtitleKind kind, string? holidayName, bool defaultEnabled = true)
    {
        if (string.IsNullOrWhiteSpace(holidayName))
        {
            return false;
        }

        string trimmed = holidayName.Trim();
        if (HolidayOverrides.TryGetValue(kind, out Dictionary<string, bool>? overrides)
            && overrides.TryGetValue(trimmed, out bool userEnabled))
        {
            return userEnabled;
        }

        return defaultEnabled;
    }

    public AppSettings Clone() => new()
    {
        FirstDayOfWeek = FirstDayOfWeek,
        ShowAdjacentMonthDays = ShowAdjacentMonthDays,
        ShowHolidayAdjustments = ShowHolidayAdjustments,
        ShowWeekNumbers = ShowWeekNumbers,
        WeekendRestBadgeMode = WeekendRestBadgeMode,
        AutoCloseOnFocusLost = AutoCloseOnFocusLost,
        AutoCheckUpdates = AutoCheckUpdates,
        AutoSyncHolidays = AutoSyncHolidays,
        IsDayDetailExpanded = IsDayDetailExpanded,
        ThemeMode = ThemeMode,
        DesktopWidgetEnabled = DesktopWidgetEnabled,
        DesktopWidgetLocked = DesktopWidgetLocked,
        DesktopWidgetAlwaysOnTop = DesktopWidgetAlwaysOnTop,
        DesktopWidgetClickThrough = DesktopWidgetClickThrough,
        DesktopWidgetOpacity = Math.Clamp(DesktopWidgetOpacity, 30, 100),
        DesktopWidgetX = DesktopWidgetX,
        DesktopWidgetY = DesktopWidgetY,
        SubtitleItems = NormalizeSubtitleItems(SubtitleItems),
        HolidayOverrides = NormalizeHolidayOverrides(HolidayOverrides)
    };

    public bool ValueEquals(AppSettings? other)
    {
        if (other is null
            || FirstDayOfWeek != other.FirstDayOfWeek
            || ShowAdjacentMonthDays != other.ShowAdjacentMonthDays
            || ShowHolidayAdjustments != other.ShowHolidayAdjustments
            || ShowWeekNumbers != other.ShowWeekNumbers
            || WeekendRestBadgeMode != other.WeekendRestBadgeMode
            || AutoCloseOnFocusLost != other.AutoCloseOnFocusLost
            || AutoCheckUpdates != other.AutoCheckUpdates
            || AutoSyncHolidays != other.AutoSyncHolidays
            || IsDayDetailExpanded != other.IsDayDetailExpanded
            || ThemeMode != other.ThemeMode
            || DesktopWidgetEnabled != other.DesktopWidgetEnabled
            || DesktopWidgetLocked != other.DesktopWidgetLocked
            || DesktopWidgetAlwaysOnTop != other.DesktopWidgetAlwaysOnTop
            || DesktopWidgetClickThrough != other.DesktopWidgetClickThrough
            || Math.Clamp(DesktopWidgetOpacity, 30, 100) != Math.Clamp(other.DesktopWidgetOpacity, 30, 100)
            || DesktopWidgetX != other.DesktopWidgetX
            || DesktopWidgetY != other.DesktopWidgetY)
        {
            return false;
        }

        List<SubtitleItemSetting> leftItems = NormalizeSubtitleItems(SubtitleItems);
        List<SubtitleItemSetting> rightItems = NormalizeSubtitleItems(other.SubtitleItems);
        if (leftItems.Count != rightItems.Count)
        {
            return false;
        }

        for (int i = 0; i < leftItems.Count; i++)
        {
            if (!leftItems[i].ValueEquals(rightItems[i]))
            {
                return false;
            }
        }

        return AreHolidayOverridesEqual(HolidayOverrides, other.HolidayOverrides);
    }

    public bool IsDefault() => ValueEquals(CreateDefault());

    public DayOfWeek ToSystemDayOfWeek() => FirstDayOfWeek switch
    {
        WeekStartDay.Sunday => DayOfWeek.Sunday,
        _ => DayOfWeek.Monday
    };

    public ElementTheme ToElementTheme() => ThemeMode switch
    {
        AppThemeMode.Light => ElementTheme.Light,
        AppThemeMode.Dark => ElementTheme.Dark,
        _ => ElementTheme.Default
    };
}
