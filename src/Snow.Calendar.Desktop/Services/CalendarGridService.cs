using Snow.Calendar.Common.Model;
using Snow.Calendar.Common.Service;
using Snow.Calendar.Desktop.Models;

namespace Snow.Calendar.Desktop.Services;

/// <summary>
/// 组装周一为首列的 7×6 月历网格数据。
/// </summary>
public sealed class CalendarGridService(ICalendarService calendarService)
{
    public const int GridCellCount = 42;

    public IReadOnlyList<CalendarDayCell> BuildMonthGrid(int year, int month, DateTime today)
    {
        DateTime firstDayOfMonth = new(year, month, 1);
        int leadingDays = ((int)firstDayOfMonth.DayOfWeek + 6) % 7;
        DateTime gridStart = firstDayOfMonth.AddDays(-leadingDays);

        DateTime[] dates = new DateTime[GridCellCount];
        for (int i = 0; i < GridCellCount; i++)
        {
            dates[i] = gridStart.AddDays(i);
        }

        List<CalendarDate> calendarDates = calendarService.GetCalendarDates(dates).ToList();
        List<CalendarDayCell> cells = new(GridCellCount);

        for (int i = 0; i < GridCellCount; i++)
        {
            DateTime date = dates[i];
            CalendarDate calendarDate = calendarDates[i];
            CalendarDay day = calendarDate.CalendarDay;
            CalendarMonth lunarMonth = calendarDate.CalendarMonth;

            string monthName = lunarMonth.LunarMonthText.TrimStart('闰');
            string lunarLabel = day.LunarDay == 1
                ? $"{(lunarMonth.IsLeapLunarMonth ? "闰" : string.Empty)}{monthName}月"
                : day.LunarDayText;

            cells.Add(new CalendarDayCell
            {
                Date = date,
                DayNumber = date.Day,
                LunarText = lunarLabel,
                IsCurrentMonth = date.Year == year && date.Month == month,
                IsToday = date.Date == today.Date,
                IsWeekend = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday
            });
        }

        return cells;
    }
}
