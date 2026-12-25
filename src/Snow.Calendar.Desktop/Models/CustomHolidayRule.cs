using Snow.Calendar.Common.Model;

namespace Snow.Calendar.Desktop.Models;

/// <summary>
/// 自定义副标题规则使用的历法类型。
/// </summary>
public enum CustomHolidayCalendarType
{
    Solar,
    Lunar
}

/// <summary>
/// 用户本地自定义的年度循环副标题/节日规则。
/// </summary>
public sealed class CustomHolidayRule
{
    private static readonly string[] LunarMonthNames =
    [
        "正月", "二月", "三月", "四月", "五月", "六月",
        "七月", "八月", "九月", "十月", "冬月", "腊月"
    ];

    private static readonly string[] LunarDayNames =
    [
        "初一", "初二", "初三", "初四", "初五", "初六", "初七", "初八", "初九", "初十",
        "十一", "十二", "十三", "十四", "十五", "十六", "十七", "十八", "十九", "二十",
        "廿一", "廿二", "廿三", "廿四", "廿五", "廿六", "廿七", "廿八", "廿九", "三十"
    ];

    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public string Name { get; set; } = string.Empty;

    public CustomHolidayCalendarType CalendarType { get; set; } = CustomHolidayCalendarType.Solar;

    public int Month { get; set; } = 1;

    public int Day { get; set; } = 1;

    public bool Enabled { get; set; } = true;

    /// <summary>
    /// 仅在农历规则下生效：是否同时匹配对应的闰月日期。
    /// </summary>
    public bool IncludeLeapMonth { get; set; }

    public bool Matches(DateTime solarDate, CalendarMonth lunarMonth, CalendarDay lunarDay)
    {
        if (!Enabled || string.IsNullOrWhiteSpace(Name))
        {
            return false;
        }

        return CalendarType switch
        {
            CustomHolidayCalendarType.Solar =>
                solarDate.Month == Month && solarDate.Day == Day,
            CustomHolidayCalendarType.Lunar =>
                lunarMonth.LunarMonth == Month
                && lunarDay.LunarDay == Day
                && (IncludeLeapMonth || !lunarMonth.IsLeapLunarMonth),
            _ => false
        };
    }

    public string CalendarTypeLabel => CalendarType == CustomHolidayCalendarType.Lunar ? "农历" : "公历";

    public string DateHint => CalendarType == CustomHolidayCalendarType.Lunar
        ? FormatLunarDate(Month, Day, IncludeLeapMonth)
        : $"{Month:D2}-{Day:D2}";

    public bool IsValid() =>
        !string.IsNullOrWhiteSpace(Name)
        && IsValidDate(CalendarType, Month, Day);

    public CustomHolidayRule Clone() => new()
    {
        Id = Id,
        Name = Name,
        CalendarType = CalendarType,
        Month = Month,
        Day = Day,
        Enabled = Enabled,
        IncludeLeapMonth = CalendarType == CustomHolidayCalendarType.Lunar && IncludeLeapMonth
    };

    public bool ValueEquals(CustomHolidayRule? other) =>
        other is not null
        && string.Equals(Id, other.Id, StringComparison.Ordinal)
        && string.Equals(Name, other.Name, StringComparison.Ordinal)
        && CalendarType == other.CalendarType
        && Month == other.Month
        && Day == other.Day
        && Enabled == other.Enabled
        && IncludeLeapMonth == other.IncludeLeapMonth;

    public static bool IsValidDate(CustomHolidayCalendarType calendarType, int month, int day)
    {
        if (month is < 1 or > 12)
        {
            return false;
        }

        return calendarType switch
        {
            // 以闰年 2024 校验公历月日，允许用户添加 2 月 29 日。
            CustomHolidayCalendarType.Solar => day >= 1 && day <= DateTime.DaysInMonth(2024, month),
            CustomHolidayCalendarType.Lunar => day is >= 1 and <= 30,
            _ => false
        };
    }

    public static string GetLunarMonthName(int month) =>
        month is >= 1 and <= 12 ? LunarMonthNames[month - 1] : $"{month}月";

    public static string GetLunarDayName(int day) =>
        day is >= 1 and <= 30 ? LunarDayNames[day - 1] : $"{day}日";

    public static string FormatLunarDate(int month, int day, bool includeLeapMonth)
    {
        string text = $"农历{GetLunarMonthName(month)}{GetLunarDayName(day)}";
        return includeLeapMonth ? $"{text}（含闰月）" : text;
    }
}
