using System.Globalization;
using Snow.Calendar.Common.Model;
using Snow.Calendar.Common.Service;
using Snow.Calendar.Desktop.Models;

namespace Snow.Calendar.Desktop.Services;

/// <summary>
/// 组装支持周起始日、动态行数与周数计算的月历网格数据。
/// </summary>
public sealed class CalendarGridService(
    ICalendarService calendarService,
    CustomHolidayService customHolidayService,
    OfflineResource resource)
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
        List<SubtitleItemSetting> subtitleItems = AppSettings.NormalizeSubtitleItems(settings.SubtitleItems);
        IReadOnlyList<CustomHolidayRule> customRules = customHolidayService.Current;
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

            (string subtitleText, bool isSpecialSubtitle) = ResolveSubtitle(date, day, lunarMonth, subtitleItems, settings, customRules, resource);

            bool isWeekend = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            bool showAdjustments = settings.ShowHolidayAdjustments;
            DayType effectiveDayType = showAdjustments
                ? day.DayType
                : (isWeekend ? DayType.Weekend : DayType.Workday);

            bool isAdjustmentHoliday = showAdjustments && day.DayType == DayType.Holiday;
            bool isAdjustmentWork = showAdjustments && day.DayType == DayType.CompensationWork;
            bool isWeekendRest = !isAdjustmentWork && IsWeekendRestBadgeDay(date, settings.WeekendRestBadgeMode);

            cells.Add(new CalendarDayCell
            {
                Date = date,
                DayNumber = date.Day,
                SubtitleText = subtitleText,
                IsSpecialSubtitle = isSpecialSubtitle,
                IsCurrentMonth = isCurrentMonth,
                IsToday = date.Date == today.Date,
                IsWeekend = isWeekend,
                DayType = effectiveDayType,
                ShowRestBadge = isAdjustmentHoliday || isWeekendRest,
                ShowWorkBadge = isAdjustmentWork,
                IsPlaceholder = false,
                IsSelected = selectedDate.HasValue && date.Date == selectedDate.Value.Date
            });
        }

        int[] weekNumbers = new int[rowCount];
        for (int row = 0; row < rowCount; row++)
        {
            // 与 Windows 日历一致：采用 FirstDay 并按每行最后一天定年，包含 1 月 1 日的跨年周统一标为第 1 周。
            DateTime rowEndDate = dates[row * ColumnsPerWeek + ColumnsPerWeek - 1];
            weekNumbers[row] = Gregorian.GetWeekOfYear(rowEndDate, CalendarWeekRule.FirstDay, firstDayOfWeek);
        }

        return new MonthGridResult
        {
            Cells = cells,
            WeekNumbers = weekNumbers,
            RowCount = rowCount
        };
    }

    public CalendarDayDetail BuildDayDetail(DateTime date, DateTime today, AppSettings settings)
    {
        DateTime targetDate = date.Date;
        DateTime todayDate = today.Date;
        CalendarDate calendarDate = calendarService.GetCalendarDate(targetDate);
        CalendarDay day = calendarDate.CalendarDay;
        CalendarMonth lunarMonth = calendarDate.CalendarMonth;
        CalendarYear lunarYear = calendarDate.CalendarYear;

        bool isWeekend = targetDate.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
        DayType effectiveDayType = settings.ShowHolidayAdjustments
            ? day.DayType
            : (isWeekend ? DayType.Weekend : DayType.Workday);

        int dayDiff = (targetDate - todayDate).Days;
        string relativeDayText = dayDiff switch
        {
            0 => "今天",
            1 => "明天",
            -1 => "昨天",
            > 1 => $"{dayDiff}天后",
            _ => $"{-dayDiff}天前"
        };

        string monthName = lunarMonth.LunarMonthText.TrimStart('闰') switch
        {
            "十一" => "冬",
            "十二" => "腊",
            var m => m
        };
        string lunarMonthLabel = $"{(lunarMonth.IsLeapLunarMonth ? "闰" : string.Empty)}{monthName}月";
        string lunarSummaryText = $"{lunarMonthLabel}{day.LunarDayText} {lunarYear.LunarYearSexagenary}{lunarYear.LunarYearAnimal}年 {lunarMonth.LunarMonthSexagenary}月 {day.LunarDaySexagenary}日";

        string recommendsText = day.Recommends.Count > 0 ? string.Join(' ', day.Recommends) : "无";
        string avoidsText = day.Avoids.Count > 0 ? string.Join(' ', day.Avoids) : "无";

        List<string> holidays = ResolveDetailHolidays(targetDate, lunarMonth, day, settings, customHolidayService.Current, resource);

        DayOfWeek firstDayOfWeek = settings.ToSystemDayOfWeek();
        int offsetFromWeekStart = ((int)targetDate.DayOfWeek - (int)firstDayOfWeek + ColumnsPerWeek) % ColumnsPerWeek;
        DateTime weekEndDate = targetDate.AddDays(ColumnsPerWeek - 1 - offsetFromWeekStart);
        int weekOfYear = Gregorian.GetWeekOfYear(weekEndDate, CalendarWeekRule.FirstDay, firstDayOfWeek);

        string solarTermSummary = FormatSolarTermSummary(day.SolarTerm, day.SolarTermDays);
        string yearProgressText = string.IsNullOrWhiteSpace(day.SolarConstellation)
            ? $"第{day.DayOfYear}天 第{weekOfYear}周"
            : $"第{day.DayOfYear}天 第{weekOfYear}周 {day.SolarConstellation}";

        return new CalendarDayDetail
        {
            Date = targetDate,
            SolarDateTitle = $"{targetDate.Year}年{targetDate.Month}月{targetDate.Day}日 {FormatChineseWeekday(targetDate.DayOfWeek)}",
            RelativeDayText = relativeDayText,
            EffectiveDayType = effectiveDayType,
            LunarSummaryText = lunarSummaryText,
            RecommendsText = recommendsText,
            AvoidsText = avoidsText,
            Holidays = holidays,
            SolarTermSummary = solarTermSummary,
            YearProgressText = yearProgressText
        };
    }

    private static string FormatChineseWeekday(DayOfWeek dayOfWeek) => dayOfWeek switch
    {
        DayOfWeek.Sunday => "星期日",
        DayOfWeek.Monday => "星期一",
        DayOfWeek.Tuesday => "星期二",
        DayOfWeek.Wednesday => "星期三",
        DayOfWeek.Thursday => "星期四",
        DayOfWeek.Friday => "星期五",
        DayOfWeek.Saturday => "星期六",
        _ => string.Empty
    };

    private static string FormatSolarTermSummary(string solarTerm, string solarTermDays)
    {
        string cleaned = solarTermDays
            .Replace("\"", string.Empty, StringComparison.Ordinal)
            .Replace("(", " · ", StringComparison.Ordinal)
            .Replace(")", string.Empty, StringComparison.Ordinal)
            .Trim();

        if (!string.IsNullOrWhiteSpace(solarTerm))
        {
            int separatorIndex = cleaned.IndexOf(" · ", StringComparison.Ordinal);
            if (separatorIndex >= 0)
            {
                return $"今日{solarTerm.Trim()}{cleaned[separatorIndex..]}";
            }

            return $"今日{solarTerm.Trim()}";
        }

        return cleaned;
    }

    private static List<string> ResolveDetailHolidays(
        DateTime solarDate,
        CalendarMonth lunarMonth,
        CalendarDay day,
        AppSettings settings,
        IReadOnlyList<CustomHolidayRule> customRules,
        OfflineResource resource)
    {
        List<SubtitleItemSetting> subtitleItems = AppSettings.NormalizeSubtitleItems(settings.SubtitleItems);
        HashSet<SubtitleKind> enabledKinds = subtitleItems
            .Where(item => item.Enabled)
            .Select(item => item.Kind)
            .ToHashSet();

        List<string> holidays = [];
        HashSet<string> seen = new(StringComparer.Ordinal);

        if (enabledKinds.Contains(SubtitleKind.CustomHoliday))
        {
            foreach (CustomHolidayRule rule in customRules)
            {
                if (rule.Matches(solarDate, lunarMonth, day))
                {
                    string name = rule.Name.Trim();
                    if (seen.Add(name))
                    {
                        holidays.Add(name);
                    }
                }
            }
        }

        if (enabledKinds.Contains(SubtitleKind.LunarHoliday)
            && !string.IsNullOrWhiteSpace(day.LunarHoliday.Key)
            && settings.IsHolidayEnabled(
                SubtitleKind.LunarHoliday,
                day.LunarHoliday.Key,
                resource.IsHolidayDefaultEnabled(SubtitleKind.LunarHoliday, day.LunarHoliday.Key)))
        {
            AddHolidayTokens(holidays, seen, day.LunarHoliday.Value, day.LunarHoliday.Key);
        }

        if (enabledKinds.Contains(SubtitleKind.SolarHoliday)
            && !string.IsNullOrWhiteSpace(day.SolarHoliday.Key)
            && settings.IsHolidayEnabled(
                SubtitleKind.SolarHoliday,
                day.SolarHoliday.Key,
                resource.IsHolidayDefaultEnabled(SubtitleKind.SolarHoliday, day.SolarHoliday.Key)))
        {
            AddHolidayTokens(holidays, seen, day.SolarHoliday.Value, day.SolarHoliday.Key);
        }

        if (enabledKinds.Contains(SubtitleKind.WeekHoliday)
            && !string.IsNullOrWhiteSpace(day.WeekDayHoliday)
            && settings.IsHolidayEnabled(
                SubtitleKind.WeekHoliday,
                day.WeekDayHoliday,
                resource.IsHolidayDefaultEnabled(SubtitleKind.WeekHoliday, day.WeekDayHoliday)))
        {
            string name = day.WeekDayHoliday.Trim();
            if (seen.Add(name))
            {
                holidays.Add(name);
            }
        }

        return holidays;
    }

    private static void AddHolidayTokens(List<string> target, HashSet<string> seen, string? rawAll, string fallbackKey)
    {
        if (!string.IsNullOrWhiteSpace(rawAll))
        {
            foreach (string token in rawAll.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (seen.Add(token))
                {
                    target.Add(token);
                }
            }
        }
        else if (!string.IsNullOrWhiteSpace(fallbackKey))
        {
            string trimmed = fallbackKey.Trim();
            if (seen.Add(trimmed))
            {
                target.Add(trimmed);
            }
        }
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

    private static bool IsWeekendRestBadgeDay(DateTime date, WeekendRestBadgeMode mode) => mode switch
    {
        WeekendRestBadgeMode.Saturday => date.DayOfWeek == DayOfWeek.Saturday,
        WeekendRestBadgeMode.Sunday => date.DayOfWeek == DayOfWeek.Sunday,
        WeekendRestBadgeMode.AlternateWeeks => date.DayOfWeek == DayOfWeek.Sunday
            || (date.DayOfWeek == DayOfWeek.Saturday && IsBigRestWeek(date)),
        _ => false
    };

    private static bool IsBigRestWeek(DateTime date)
    {
        // 以 2024-01-01（周一）为第 0 周起点，偶数为大周（周六周日双休）、奇数为小周（仅周日休）。
        int weekIndex = (int)Math.Floor((date.Date - new DateTime(2024, 1, 1)).TotalDays / 7.0);
        return (weekIndex & 1) == 0;
    }

    /// <summary>
    /// 按用户勾选状态与优先级顺序取首个命中的副标题项；若均未启用或无内容则返回空。
    /// </summary>
    private static (string Text, bool IsSpecial) ResolveSubtitle(
        DateTime solarDate,
        CalendarDay day,
        CalendarMonth lunarMonth,
        IReadOnlyList<SubtitleItemSetting> subtitleItems,
        AppSettings settings,
        IReadOnlyList<CustomHolidayRule> customRules,
        OfflineResource resource)
    {
        foreach (SubtitleItemSetting item in subtitleItems)
        {
            if (!item.Enabled)
            {
                continue;
            }

            switch (item.Kind)
            {
                case SubtitleKind.CustomHoliday:
                    foreach (CustomHolidayRule rule in customRules)
                    {
                        if (rule.Matches(solarDate, lunarMonth, day))
                        {
                            return (rule.Name.Trim(), true);
                        }
                    }
                    break;

                case SubtitleKind.SolarTerm:
                    if (!string.IsNullOrWhiteSpace(day.SolarTerm))
                    {
                        return (day.SolarTerm.Trim(), true);
                    }
                    break;

                case SubtitleKind.LunarHoliday:
                    if (!string.IsNullOrWhiteSpace(day.LunarHoliday.Key))
                    {
                        string name = day.LunarHoliday.Key.Trim();
                        if (settings.IsHolidayEnabled(
                            SubtitleKind.LunarHoliday,
                            name,
                            resource.IsHolidayDefaultEnabled(SubtitleKind.LunarHoliday, name)))
                        {
                            return (name, true);
                        }
                    }
                    break;

                case SubtitleKind.SolarHoliday:
                    if (!string.IsNullOrWhiteSpace(day.SolarHoliday.Key))
                    {
                        string name = day.SolarHoliday.Key.Trim();
                        if (settings.IsHolidayEnabled(
                            SubtitleKind.SolarHoliday,
                            name,
                            resource.IsHolidayDefaultEnabled(SubtitleKind.SolarHoliday, name)))
                        {
                            return (name, true);
                        }
                    }
                    break;

                case SubtitleKind.WeekHoliday:
                    if (!string.IsNullOrWhiteSpace(day.WeekDayHoliday))
                    {
                        string name = day.WeekDayHoliday.Trim();
                        if (settings.IsHolidayEnabled(
                            SubtitleKind.WeekHoliday,
                            name,
                            resource.IsHolidayDefaultEnabled(SubtitleKind.WeekHoliday, name)))
                        {
                            return (name, true);
                        }
                    }
                    break;

                case SubtitleKind.LunarDate:
                    if (day.LunarDay == 1)
                    {
                        string monthName = lunarMonth.LunarMonthText.TrimStart('闰');
                        string monthLabel = $"{(lunarMonth.IsLeapLunarMonth ? "闰" : string.Empty)}{monthName}月";
                        return (monthLabel, false);
                    }

                    if (!string.IsNullOrWhiteSpace(day.LunarDayText))
                    {
                        return (day.LunarDayText.Trim(), false);
                    }
                    break;
            }
        }

        return (string.Empty, false);
    }
}
