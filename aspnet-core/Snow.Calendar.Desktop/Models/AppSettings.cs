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
/// 日期单元下方单行副标题的优先级项类别。
/// </summary>
public enum SubtitleKind
{
    CustomHoliday,
    ImportantHoliday,
    SolarTerm,
    NormalHoliday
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
        SubtitleKind.ImportantHoliday,
        SubtitleKind.SolarTerm,
        SubtitleKind.NormalHoliday
    ];

    /// <summary>
    /// 默认归入「重要节日」档位的内置节日（列表顺序即同日冲突时的显示优先级）。
    /// </summary>
    public static readonly string[] DefaultImportantHolidays =
    [
        "春节",
        "除夕",
        "国庆节",
        "中秋节",
        "端午节",
        "元旦",
        "五一国际劳动节",
        "元宵节",
        "重阳节",
        "七夕情人节"
    ];

    /// <summary>
    /// 默认归入「普通节日」档位的内置节日（列表顺序即同日冲突时的显示优先级）。
    /// </summary>
    public static readonly string[] DefaultNormalHolidays =
    [
        "中元节",
        "腊八节",
        "北方小年(扫房)",
        "南方小年(掸尘)",
        "情人节",
        "三八妇女节",
        "植树节",
        "消费者权益日",
        "愚人节",
        "五四青年节",
        "母亲节",
        "国际儿童节",
        "父亲节",
        "建党节",
        "建军节",
        "中国人民抗日战争胜利纪念日",
        "教师节",
        "九·一八事变纪念日",
        "万圣节",
        "感恩节",
        "南京大屠杀死难者国家公祭日",
        "平安夜",
        "圣诞节"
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

    public int? SettingsWindowWidth { get; set; }

    public int? SettingsWindowHeight { get; set; }

    public List<SubtitleItemSetting> SubtitleItems { get; set; } = CreateDefaultSubtitleItems();

    /// <summary>
    /// 「重要节日」档位中已启用的内置节日（列表顺序即同日冲突时的显示优先级）。
    /// </summary>
    public List<string> ImportantHolidays { get; set; } = CreateDefaultImportantHolidays();

    /// <summary>
    /// 「普通节日」档位中已启用的内置节日（列表顺序即同日冲突时的显示优先级）。
    /// </summary>
    public List<string> NormalHolidays { get; set; } = CreateDefaultNormalHolidays();

    public static AppSettings CreateDefault() => new();

    public static List<SubtitleItemSetting> CreateDefaultSubtitleItems() =>
        DefaultSubtitleOrder
            .Select(kind => new SubtitleItemSetting { Kind = kind, Enabled = true })
            .ToList();

    public static List<string> CreateDefaultImportantHolidays() => [.. DefaultImportantHolidays];

    public static List<string> CreateDefaultNormalHolidays() => [.. DefaultNormalHolidays];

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

    public static (List<string> Important, List<string> Normal) NormalizeHolidayTiers(
        IEnumerable<string>? importantSource,
        IEnumerable<string>? normalSource)
    {
        List<string> important = [];
        List<string> normal = [];
        HashSet<string> seen = new(StringComparer.Ordinal);

        if (importantSource is not null)
        {
            foreach (string? raw in importantSource)
            {
                string trimmed = raw?.Trim() ?? string.Empty;
                if (!string.IsNullOrEmpty(trimmed) && seen.Add(trimmed))
                {
                    important.Add(trimmed);
                }
            }
        }

        if (normalSource is not null)
        {
            foreach (string? raw in normalSource)
            {
                string trimmed = raw?.Trim() ?? string.Empty;
                if (!string.IsNullOrEmpty(trimmed) && seen.Add(trimmed))
                {
                    normal.Add(trimmed);
                }
            }
        }

        return (important, normal);
    }

    public static bool AreSubtitleItemsEqual(
        IEnumerable<SubtitleItemSetting>? left,
        IEnumerable<SubtitleItemSetting>? right)
    {
        List<SubtitleItemSetting> leftNormalized = NormalizeSubtitleItems(left);
        List<SubtitleItemSetting> rightNormalized = NormalizeSubtitleItems(right);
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

    public static bool AreHolidayTiersEqual(
        IEnumerable<string>? leftImportant,
        IEnumerable<string>? leftNormal,
        IEnumerable<string>? rightImportant,
        IEnumerable<string>? rightNormal)
    {
        (List<string> lImp, List<string> lNorm) = NormalizeHolidayTiers(leftImportant, leftNormal);
        (List<string> rImp, List<string> rNorm) = NormalizeHolidayTiers(rightImportant, rightNormal);
        return lImp.SequenceEqual(rImp, StringComparer.Ordinal)
            && lNorm.SequenceEqual(rNorm, StringComparer.Ordinal);
    }

    public HolidayTier GetHolidayTier(string? holidayName)
    {
        if (string.IsNullOrWhiteSpace(holidayName))
        {
            return HolidayTier.Hidden;
        }

        string trimmed = holidayName.Trim();
        if (ImportantHolidays.Contains(trimmed, StringComparer.Ordinal))
        {
            return HolidayTier.Important;
        }

        if (NormalHolidays.Contains(trimmed, StringComparer.Ordinal))
        {
            return HolidayTier.Normal;
        }

        return HolidayTier.Hidden;
    }

    public void SetHolidayTier(string holidayName, HolidayTier targetTier)
    {
        string trimmed = holidayName?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(trimmed))
        {
            return;
        }

        ImportantHolidays.RemoveAll(name => string.Equals(name, trimmed, StringComparison.Ordinal));
        NormalHolidays.RemoveAll(name => string.Equals(name, trimmed, StringComparison.Ordinal));

        switch (targetTier)
        {
            case HolidayTier.Important:
                ImportantHolidays.Add(trimmed);
                break;
            case HolidayTier.Normal:
                NormalHolidays.Add(trimmed);
                break;
        }
    }

    public AppSettings Clone()
    {
        (List<string> important, List<string> normal) = NormalizeHolidayTiers(ImportantHolidays, NormalHolidays);
        return new AppSettings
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
            SettingsWindowWidth = SettingsWindowWidth,
            SettingsWindowHeight = SettingsWindowHeight,
            SubtitleItems = NormalizeSubtitleItems(SubtitleItems),
            ImportantHolidays = important,
            NormalHolidays = normal
        };
    }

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
            || DesktopWidgetY != other.DesktopWidgetY
            || SettingsWindowWidth != other.SettingsWindowWidth
            || SettingsWindowHeight != other.SettingsWindowHeight)
        {
            return false;
        }

        return AreSubtitleItemsEqual(SubtitleItems, other.SubtitleItems)
            && AreHolidayTiersEqual(ImportantHolidays, NormalHolidays, other.ImportantHolidays, other.NormalHolidays);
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
