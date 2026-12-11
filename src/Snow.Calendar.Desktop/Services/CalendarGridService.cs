using System.Globalization;
using Snow.Calendar.Common.Model;
using Snow.Calendar.Common.Service;
using Snow.Calendar.Desktop.Models;

namespace Snow.Calendar.Desktop.Services;

/// <summary>
/// 组装支持周起始日、动态行数与周数计算的月历网格数据。
/// </summary>
public sealed class CalendarGridService(ICalendarService calendarService)
{
    public const int ColumnsPerWeek = 7;
    public const int MaxRowCount = 6;
    public const int GridCellCount = ColumnsPerWeek * MaxRowCount;

    private static readonly GregorianCalendar Gregorian = new();

    public MonthGridResult BuildMonthGrid(
        int year,
        int month,
        DateTime today,
        DateTime? selectedDate,
        AppSettings settings)
    {
        DayOfWeek firstDayOfWeek = settings.ToSystemDayOfWeek();
        DateTime firstDayOfMonth = new(year, month, 1);
        int leadingDays = ((int)firstDayOfMonth.DayOfWeek - (int)firstDayOfWeek + ColumnsPerWeek) % ColumnsPerWeek;

        int rowCount = settings.ShowAdjacentMonthDays
            ? MaxRowCount
            : (leadingDays + DateTime.DaysInMonth(year, month) + ColumnsPerWeek - 1) / ColumnsPerWeek;

        int totalCells = rowCount * ColumnsPerWeek;
        DateTime gridStart = firstDayOfMonth.AddDays(-leadingDays);

        DateTime[] dates = new DateTime[totalCells];
        List<DateTime> queryDates = new(totalCells);
        bool[] isCurrentMonthFlags = new bool[totalCells];

        for (int i = 0; i < totalCells; i++)
        {
            DateTime date = gridStart.AddDays(i);
            dates[i] = date;

            bool isCurrentMonth = date.Year == year && date.Month == month;
            isCurrentMonthFlags[i] = isCurrentMonth;

            if (settings.ShowAdjacentMonthDays || isCurrentMonth)
            {
                queryDates.Add(date);
            }
        }

        List<CalendarDate> calendarDates = calendarService.GetCalendarDates(queryDates).ToList();
        List<CalendarDayCell> cells = new(totalCells);
        int calendarDateIndex = 0;

        for (int i = 0; i < totalCells; i++)
        {
            DateTime date = dates[i];
            bool isCurrentMonth = isCurrentMonthFlags[i];

            if (!settings.ShowAdjacentMonthDays && !isCurrentMonth)
            {
                cells.Add(new CalendarDayCell
                {
                    Date = date,
                    DayNumber = date.Day,
                    SubtitleText = string.Empty,
                    IsSpecialSubtitle = false,
                    IsCurrentMonth = false,
                    IsToday = false,
                    IsWeekend = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday,
                    DayType = DayType.Workday,
                    IsPlaceholder = true,
                    IsSelected = false
                });
                continue;
            }

            CalendarDate calendarDate = calendarDates[calendarDateIndex++];
            CalendarDay day = calendarDate.CalendarDay;
            CalendarMonth lunarMonth = calendarDate.CalendarMonth;

            (string subtitleText, bool isSpecialSubtitle) = ResolveSubtitle(day, lunarMonth);

            cells.Add(new CalendarDayCell
            {
                Date = date,
                DayNumber = date.Day,
                SubtitleText = subtitleText,
                IsSpecialSubtitle = isSpecialSubtitle,
                IsCurrentMonth = isCurrentMonth,
                IsToday = date.Date == today.Date,
                IsWeekend = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday,
                DayType = day.DayType,
                IsPlaceholder = false,
                IsSelected = selectedDate.HasValue && date.Date == selectedDate.Value.Date
            });
        }

        int[] weekNumbers = new int[rowCount];
        for (int row = 0; row < rowCount; row++)
        {
            int rowStart = row * ColumnsPerWeek;
            DateTime anchorDate = dates[rowStart];

            // 跨年周行按该行内属于当前浏览月份的首个日期计算周号（12 月末显示 53，1 月初显示 1）。
            for (int col = 0; col < ColumnsPerWeek; col++)
            {
                if (isCurrentMonthFlags[rowStart + col])
                {
                    anchorDate = dates[rowStart + col];
                    break;
                }
            }

            weekNumbers[row] = Gregorian.GetWeekOfYear(anchorDate, CalendarWeekRule.FirstDay, firstDayOfWeek);
        }

        return new MonthGridResult
        {
            Cells = cells,
            WeekNumbers = weekNumbers,
            RowCount = rowCount
        };
    }

    public static WeekdayHeaderItem[] BuildWeekdayHeaders(WeekStartDay weekStartDay) =>
        weekStartDay == WeekStartDay.Sunday
            ? new[]
            {
                new WeekdayHeaderItem { Label = "日", IsWeekend = true },
                new WeekdayHeaderItem { Label = "一", IsWeekend = false },
                new WeekdayHeaderItem { Label = "二", IsWeekend = false },
                new WeekdayHeaderItem { Label = "三", IsWeekend = false },
                new WeekdayHeaderItem { Label = "四", IsWeekend = false },
                new WeekdayHeaderItem { Label = "五", IsWeekend = false },
                new WeekdayHeaderItem { Label = "六", IsWeekend = true }
            }
            : new[]
            {
                new WeekdayHeaderItem { Label = "一", IsWeekend = false },
                new WeekdayHeaderItem { Label = "二", IsWeekend = false },
                new WeekdayHeaderItem { Label = "三", IsWeekend = false },
                new WeekdayHeaderItem { Label = "四", IsWeekend = false },
                new WeekdayHeaderItem { Label = "五", IsWeekend = false },
                new WeekdayHeaderItem { Label = "六", IsWeekend = true },
                new WeekdayHeaderItem { Label = "日", IsWeekend = true }
            };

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
