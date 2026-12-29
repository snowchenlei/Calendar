using Snow.Calendar.Common.Model;

namespace Snow.Calendar.Desktop.Models;

/// <summary>
/// 托盘日历浮窗左侧展开的单日详情展示模型。
/// </summary>
public sealed class CalendarDayDetail
{
    public required DateTime Date { get; init; }

    public required string SolarDateTitle { get; init; }

    public required string RelativeDayText { get; init; }

    public required DayType EffectiveDayType { get; init; }

    public required string LunarSummaryText { get; init; }

    public required string RecommendsText { get; init; }

    public required string AvoidsText { get; init; }

    public required IReadOnlyList<string> Holidays { get; init; }

    public required string NextHolidaySummary { get; init; }

    public required string SolarTermSummary { get; init; }

    public required string YearProgressText { get; init; }

    public bool HasHolidays => Holidays.Count > 0;

    public bool HasNextHoliday => !string.IsNullOrWhiteSpace(NextHolidaySummary);
}
