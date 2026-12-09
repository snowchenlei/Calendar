namespace Snow.Calendar.Desktop.Models;

/// <summary>
/// 7×6 月历网格中的单个日期单元模型。
/// </summary>
public sealed class CalendarDayCell
{
    public required DateTime Date { get; init; }

    public required int DayNumber { get; init; }

    public required string LunarText { get; init; }

    public required bool IsCurrentMonth { get; init; }

    public required bool IsToday { get; init; }

    public required bool IsWeekend { get; init; }

    public double CellOpacity => IsCurrentMonth ? 1.0 : 0.38;
}
