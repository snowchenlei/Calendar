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
    /// 按副标题类别记录被用户取消勾选的具体节日名称（默认空集合表示全部启用）。
    /// </summary>
    public Dictionary<SubtitleKind, List<string>> DisabledHolidays { get; set; } = [];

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

    public static Dictionary<SubtitleKind, List<string>> NormalizeDisabledHolidays(
        IDictionary<SubtitleKind, List<string>>? source)
    {
        Dictionary<SubtitleKind, List<string>> normalized = [];
        if (source is null)
        {
            return normalized;
        }

        foreach ((SubtitleKind kind, List<string>? names) in source)
        {
            if (!Enum.IsDefined(kind) || names is null || names.Count == 0)
            {
                continue;
            }

            List<string> cleaned = names
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Select(n => n.Trim())
                .Distinct(StringComparer.Ordinal)
                .OrderBy(n => n, StringComparer.Ordinal)
                .ToList();

            if (cleaned.Count > 0)
            {
                normalized[kind] = cleaned;
            }
        }

        return normalized;
    }

    public bool IsHolidayEnabled(SubtitleKind kind, string? holidayName)
    {
        if (string.IsNullOrWhiteSpace(holidayName))
        {
            return false;
        }

        if (!DisabledHolidays.TryGetValue(kind, out List<string>? disabledList) || disabledList.Count == 0)
        {
            return true;
        }

        string trimmed = holidayName.Trim();
        return !disabledList.Contains(trimmed, StringComparer.Ordinal);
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
        DisabledHolidays = NormalizeDisabledHolidays(DisabledHolidays)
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

        Dictionary<SubtitleKind, List<string>> leftDisabled = NormalizeDisabledHolidays(DisabledHolidays);
        Dictionary<SubtitleKind, List<string>> rightDisabled = NormalizeDisabledHolidays(other.DisabledHolidays);
        if (leftDisabled.Count != rightDisabled.Count)
        {
            return false;
        }

        foreach ((SubtitleKind kind, List<string> leftNames) in leftDisabled)
        {
            if (!rightDisabled.TryGetValue(kind, out List<string>? rightNames)
                || !leftNames.SequenceEqual(rightNames, StringComparer.Ordinal))
            {
                return false;
            }
        }

        return true;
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
