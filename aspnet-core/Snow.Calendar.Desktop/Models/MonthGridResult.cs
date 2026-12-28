namespace Snow.Calendar.Desktop.Models;

/// <summary>
/// 单月日历网格组装结果，包含日期单元格、动态行数与每行对应周号。
/// </summary>
public sealed class MonthGridResult
{
    public required IReadOnlyList<CalendarDayCell> Cells { get; init; }

    public required IReadOnlyList<int> WeekNumbers { get; init; }

    public required int RowCount { get; init; }
}
