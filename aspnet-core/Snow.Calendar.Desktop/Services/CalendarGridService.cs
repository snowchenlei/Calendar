using System.Globalization;
using Snow.Calendar.Common.Model;
using Snow.Calendar.Common.Service;
using Snow.Calendar.Desktop.Models;
using tyme.lunar;
using tyme.solar;

namespace Snow.Calendar.Desktop.Services;

/// <summary>
/// 组装支持周起始日、动态行数与周数计算的月历网格数据。
/// </summary>
public sealed class CalendarGridService(
    ICalendarService calendarService,
    IHolidayHelper holidayHelper,
    CustomHolidayService customHolidayService)
{
    public const int ColumnsPerWeek = 7;
    public const int MaxRowCount = 6;
    public const int GridCellCount = ColumnsPerWeek * MaxRowCount;
    private const int MaxNextHolidaySearchDays = 400;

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

            (string subtitleText, bool isSpecialSubtitle) = ResolveSubtitle(date, day, lunarMonth, subtitleItems, settings, customRules);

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

        List<string> holidays = ResolveDetailHolidays(targetDate, lunarMonth, day, settings, customHolidayService.Current);
        string nextHolidaySummary = ResolveNextImportantHolidaySummary(targetDate, settings);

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
            NextHolidaySummary = nextHolidaySummary,
            SolarTermSummary = solarTermSummary,
            YearProgressText = yearProgressText
        };
    }

    private string ResolveNextImportantHolidaySummary(DateTime targetDate, AppSettings settings)
    {
        List<SubtitleItemSetting> subtitleItems = AppSettings.NormalizeSubtitleItems(settings.SubtitleItems);
        bool isImportantEnabled = subtitleItems.Any(item => item.Kind == SubtitleKind.ImportantHoliday && item.Enabled);
        if (!isImportantEnabled || settings.ImportantHolidays.Count == 0)
        {
            return string.Empty;
        }

        IReadOnlyList<string> importantOrder = settings.ImportantHolidays;
        int maxDays = Math.Min(MaxNextHolidaySearchDays, (DateTime.MaxValue.Date - targetDate).Days);

        for (int offset = 1; offset <= maxDays; offset++)
        {
            DateTime candidateDate = targetDate.AddDays(offset);
            SolarDay solarDay = SolarDay.FromYmd(candidateDate.Year, candidateDate.Month, candidateDate.Day);
            LunarDay lunarDay = solarDay.GetLunarDay();

            int bestIndex = int.MaxValue;
            string? bestShortName = null;

            KeyValuePair<string, string> lunarHoliday = holidayHelper.GetLunarHoliday(lunarDay);
            if (!string.IsNullOrWhiteSpace(lunarHoliday.Key))
            {
                string name = lunarHoliday.Key.Trim();
                int index = IndexOfOrdinal(importantOrder, name);
                if (index >= 0 && index < bestIndex)
                {
                    bestIndex = index;
                    string shortName = holidayHelper.GetLunarHolidayShortName(lunarDay);
                    bestShortName = string.IsNullOrWhiteSpace(shortName) ? name : shortName.Trim();
                }
            }

            KeyValuePair<string, string> solarHoliday = holidayHelper.GetSolarHoliday(candidateDate);
            if (!string.IsNullOrWhiteSpace(solarHoliday.Key))
            {
                string name = solarHoliday.Key.Trim();
                int index = IndexOfOrdinal(importantOrder, name);
                if (index >= 0 && index < bestIndex)
                {
                    bestIndex = index;
                    string shortName = holidayHelper.GetSolarHolidayShortName(candidateDate);
                    bestShortName = string.IsNullOrWhiteSpace(shortName) ? name : shortName.Trim();
                }
            }

            string weekDayHoliday = holidayHelper.GetWeekDayHoliday(candidateDate);
            if (!string.IsNullOrWhiteSpace(weekDayHoliday))
            {
                string name = weekDayHoliday.Trim();
                int index = IndexOfOrdinal(importantOrder, name);
                if (index >= 0 && index < bestIndex)
                {
                    bestIndex = index;
                    string shortName = holidayHelper.GetWeekDayHolidayShortName(candidateDate);
                    bestShortName = string.IsNullOrWhiteSpace(shortName) ? name : shortName.Trim();
                }
            }

            if (!string.IsNullOrWhiteSpace(bestShortName))
            {
                return $"距{bestShortName}还有{offset}天";
            }
        }

        return string.Empty;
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
        IReadOnlyList<CustomHolidayRule> customRules)
    {
        List<SubtitleItemSetting> subtitleItems = AppSettings.NormalizeSubtitleItems(settings.SubtitleItems);
        List<string> holidays = [];
        HashSet<string> seen = new(StringComparer.Ordinal);
        List<(string Name, string ShortName, string? AllNames)> builtInCandidates = CollectBuiltInHolidayCandidates(day);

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
                            string name = rule.Name.Trim();
                            if (seen.Add(name))
                            {
                                holidays.Add(name);
                            }
                        }
                    }
                    break;

                case SubtitleKind.ImportantHoliday:
                    AppendMatchedTierHolidays(holidays, seen, builtInCandidates, settings.ImportantHolidays);
                    break;

                case SubtitleKind.NormalHoliday:
                    AppendMatchedTierHolidays(holidays, seen, builtInCandidates, settings.NormalHolidays);
                    break;
            }
        }

        return holidays;
    }

    private static List<(string Name, string ShortName, string? AllNames)> CollectBuiltInHolidayCandidates(CalendarDay day)
    {
        List<(string Name, string ShortName, string? AllNames)> candidates = [];

        if (!string.IsNullOrWhiteSpace(day.LunarHoliday.Key))
        {
            string name = day.LunarHoliday.Key.Trim();
            string shortName = string.IsNullOrWhiteSpace(day.LunarHolidayShortName)
                ? name
                : day.LunarHolidayShortName.Trim();
            candidates.Add((name, shortName, day.LunarHoliday.Value));
        }

        if (!string.IsNullOrWhiteSpace(day.SolarHoliday.Key))
        {
            string name = day.SolarHoliday.Key.Trim();
            string shortName = string.IsNullOrWhiteSpace(day.SolarHolidayShortName)
                ? name
                : day.SolarHolidayShortName.Trim();
            candidates.Add((name, shortName, day.SolarHoliday.Value));
        }

        if (!string.IsNullOrWhiteSpace(day.WeekDayHoliday))
        {
            string weekName = day.WeekDayHoliday.Trim();
            string weekShortName = string.IsNullOrWhiteSpace(day.WeekDayHolidayShortName)
                ? weekName
                : day.WeekDayHolidayShortName.Trim();
            candidates.Add((weekName, weekShortName, weekName));
        }

        return candidates;
    }

    private static void AppendMatchedTierHolidays(
        List<string> target,
        HashSet<string> seen,
        IReadOnlyList<(string Name, string ShortName, string? AllNames)> candidates,
        IReadOnlyList<string> tierOrder)
    {
        if (candidates.Count == 0 || tierOrder.Count == 0)
        {
            return;
        }

        List<(int PriorityIndex, string Name, string? AllNames)> matched = [];
        foreach ((string name, _, string? allNames) in candidates)
        {
            int index = IndexOfOrdinal(tierOrder, name);
            if (index >= 0)
            {
                matched.Add((index, name, allNames));
            }
        }

        matched.Sort((a, b) => a.PriorityIndex.CompareTo(b.PriorityIndex));
        foreach ((_, string name, string? allNames) in matched)
        {
            AddHolidayTokens(target, seen, allNames, name);
        }
    }

    private static string? FindHighestPriorityHolidayShortName(
        IReadOnlyList<(string Name, string ShortName, string? AllNames)> candidates,
        IReadOnlyList<string> tierOrder)
    {
        if (candidates.Count == 0 || tierOrder.Count == 0)
        {
            return null;
        }

        int bestIndex = int.MaxValue;
        string? bestShortName = null;

        foreach ((string name, string shortName, _) in candidates)
        {
            int index = IndexOfOrdinal(tierOrder, name);
            if (index >= 0 && index < bestIndex)
            {
                bestIndex = index;
                bestShortName = shortName;
            }
        }

        return bestShortName;
    }

    private static int IndexOfOrdinal(IReadOnlyList<string> list, string target)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (string.Equals(list[i], target, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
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
    /// 按用户勾选状态与优先级顺序取首个命中的副标题项；同档位同日命中多个节日时按档位内排序取首项。
    /// </summary>
    private static (string Text, bool IsSpecial) ResolveSubtitle(
        DateTime solarDate,
        CalendarDay day,
        CalendarMonth lunarMonth,
        IReadOnlyList<SubtitleItemSetting> subtitleItems,
        AppSettings settings,
        IReadOnlyList<CustomHolidayRule> customRules)
    {
        List<(string Name, string ShortName, string? AllNames)>? builtInCandidates = null;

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

                case SubtitleKind.ImportantHoliday:
                    builtInCandidates ??= CollectBuiltInHolidayCandidates(day);
                    if (FindHighestPriorityHolidayShortName(builtInCandidates, settings.ImportantHolidays) is string importantShortName)
                    {
                        return (importantShortName, true);
                    }
                    break;

                case SubtitleKind.SolarTerm:
                    if (!string.IsNullOrWhiteSpace(day.SolarTerm))
                    {
                        return (day.SolarTerm.Trim(), true);
                    }
                    break;

                case SubtitleKind.NormalHoliday:
                    builtInCandidates ??= CollectBuiltInHolidayCandidates(day);
                    if (FindHighestPriorityHolidayShortName(builtInCandidates, settings.NormalHolidays) is string normalShortName)
                    {
                        return (normalShortName, true);
                    }
                    break;
            }
        }

        // 未命中任何已启用的节日或节气时，固定以农历日期兜底显示。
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

        return (string.Empty, false);
    }
}
