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

    public IReadOnlyList<CalendarDayCell> BuildMonthGrid(
        int year,
        int month,
        DateTime today,
        DateTime? selectedDate = null)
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

            (string subtitleText, bool isSpecialSubtitle) = ResolveSubtitle(day, lunarMonth);

            cells.Add(new CalendarDayCell
            {
                Date = date,
                DayNumber = date.Day,
                SubtitleText = subtitleText,
                IsSpecialSubtitle = isSpecialSubtitle,
                IsCurrentMonth = date.Year == year && date.Month == month,
                IsToday = date.Date == today.Date,
                IsWeekend = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday,
                DayType = day.DayType,
                IsSelected = selectedDate.HasValue && date.Date == selectedDate.Value.Date
            });
        }

        return cells;
    }

    /// <summary>
    /// 严格按「二十四节气 > 农历传统节日 > 公历文化节日 > 周次节日 > 农历初一月份名 > 农历日」优先级取首项。
    /// </summary>
    private static (string Text, bool IsSpecial) ResolveSubtitle(CalendarDay day, CalendarMonth lunarMonth)
    {
        if (!string.IsNullOrWhiteSpace(day.SolarTerm))
        {
            return (day.SolarTerm.Trim(), true);
        }

        if (!string.IsNullOrWhiteSpace(day.LunarHoliday.Key))
        {
            return (day.LunarHoliday.Key.Trim(), true);
        }

        if (!string.IsNullOrWhiteSpace(day.SolarHoliday.Key))
        {
            return (day.SolarHoliday.Key.Trim(), true);
        }

        if (!string.IsNullOrWhiteSpace(day.WeekDayHoliday))
        {
            return (day.WeekDayHoliday.Trim(), true);
        }

        if (day.LunarDay == 1)
        {
            string monthName = lunarMonth.LunarMonthText.TrimStart('闰');
            string monthLabel = $"{(lunarMonth.IsLeapLunarMonth ? "闰" : string.Empty)}{monthName}月";
            return (monthLabel, false);
        }

        return (day.LunarDayText, false);
    }
}
