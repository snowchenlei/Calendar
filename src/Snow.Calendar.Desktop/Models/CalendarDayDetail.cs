using Snow.Calendar.Common.Model;

namespace Snow.Calendar.Desktop.Models;

/// <summary>
/// 托盘日历浮窗左侧展开的单日详情展示模型。
/// </summary>
public sealed class CalendarDayDetail
{
    public required DateTime Date { get; init; }

    public required string SolarDateTitle { get; init; }

    public required string WeekdayText { get; init; }

    public required string RelativeDayText { get; init; }

    public required DayType EffectiveDayType { get; init; }

    public required string DayTypeLabel { get; init; }

    public required string LunarDateText { get; init; }

    public required string SexagenaryText { get; init; }

    public required IReadOnlyList<string> Holidays { get; init; }

    public required string SolarTermSummary { get; init; }

    public required string YearProgressText { get; init; }

    public bool HasHolidays => Holidays.Count > 0;
}
