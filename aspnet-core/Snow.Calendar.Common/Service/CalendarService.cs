using Snow.Calendar.Common.Model;
using tyme.lunar;
using tyme.sixtycycle;
using tyme.solar;

namespace Snow.Calendar.Common.Service
{
    /// <summary>
    /// 万年历日期查询与组装服务
    /// </summary>
    public interface ICalendarService
    {
        /// <summary>
        /// 公历日期集合转万年历日期集合
        /// </summary>
        IEnumerable<CalendarDate> GetCalendarDates(IEnumerable<DateTime> dts);

        /// <summary>
        /// 公历日期转万年历日期
        /// </summary>
        CalendarDate GetCalendarDate(DateTime dt);
    }

    /// <summary>
    /// 万年历日期查询与组装服务（无状态，基于 tyme4net）
    /// </summary>
    public class CalendarService(
        IHolidayHelper holidayHelper,
        Constellation constellation) : ICalendarService
    {
        private const string ChineseNumber = "零一二三四五六七八九";

        public IEnumerable<CalendarDate> GetCalendarDates(IEnumerable<DateTime> dts)
        {
            foreach (DateTime dt in dts)
            {
                yield return GetCalendarDate(dt);
            }
        }

        public CalendarDate GetCalendarDate(DateTime dt)
        {
            SolarDay solarDay = SolarDay.FromYmd(dt.Year, dt.Month, dt.Day);
            LunarDay lunarDay = solarDay.GetLunarDay();
            LunarMonth lunarMonth = lunarDay.LunarMonth;
            LunarYear lunarYear = lunarMonth.LunarYear;

            SixtyCycle yearCycle = lunarYear.SixtyCycle;
            SixtyCycle monthCycle = lunarMonth.SixtyCycle;
            SixtyCycle dayCycle = lunarDay.SixtyCycle;

            SolarTermDay termDay = solarDay.TermDay;
            tyme.solar.SolarTerm currentTerm = termDay.SolarTerm;
            tyme.solar.SolarTerm nextTerm = currentTerm.Next(1);
            int daysToNextTerm = nextTerm.GetSolarDay().Subtract(solarDay);

            ConstellationInfo constellationInfo = constellation.GetConstellation(solarDay);

            string lunarYearText = FormatLunarYearText(lunarYear.Year);
            string lunarMonthText = lunarMonth.GetName().TrimEnd('月');
            string lunarDayText = lunarDay.GetName();
            string yearSexagenary = yearCycle.GetName();
            string monthSexagenary = monthCycle.GetName();
            string daySexagenary = dayCycle.GetName();
            string yearAnimal = yearCycle.EarthBranch.GetZodiac().GetName();

            KeyValuePair<string, string> lunarHoliday = holidayHelper.GetLunarHoliday(lunarDay);
            string lunarHolidayShortName = holidayHelper.GetLunarHolidayShortName(lunarDay);
            KeyValuePair<string, string> solarHoliday = holidayHelper.GetSolarHoliday(dt);
            string solarHolidayShortName = holidayHelper.GetSolarHolidayShortName(dt);
            string weekDayHoliday = holidayHelper.GetWeekDayHoliday(dt);
            string weekDayHolidayShortName = holidayHelper.GetWeekDayHolidayShortName(dt);
            List<string> holidays = BuildHolidayList(lunarHoliday, solarHoliday, weekDayHoliday);

            return new CalendarDate
            {
                CurrentDate = dt.ToString("D"),
                LunarText = $"{lunarYearText}年{lunarMonthText}月{lunarDayText}",
                LunarDateSexagenary = $"{yearSexagenary}({yearAnimal})年{monthSexagenary}月{daySexagenary}日",
                CalendarYear = new CalendarYear
                {
                    CurrentYear = dt.Year,
                    DaysOfYear = DateTime.IsLeapYear(dt.Year) ? 366 : 365,
                    LunarYear = lunarYear.Year,
                    LunarYearText = lunarYearText,
                    LunarYearLeapMonth = lunarYear.LeapMonth,
                    IsLeapLunarYear = lunarYear.LeapMonth > 0,
                    LunarYearAnimal = yearAnimal,
                    SolarBirthStone = constellationInfo.SolarBirthStone,
                    LunarYearSexagenary = yearSexagenary,
                    LunarYearNaYinFiveElements = yearCycle.Sound.GetName(),
                },
                CalendarMonth = new CalendarMonth
                {
                    CurrentMonth = dt.Month,
                    LunarMonth = lunarMonth.Month,
                    LunarMonthText = lunarMonthText,
                    LunarMonthSexagenary = monthSexagenary,
                    IsLeapLunarMonth = lunarMonth.IsLeap,
                    IsBiglunarMonth = lunarMonth.DayCount == 30,
                    IsBigMonth = solarDay.SolarMonth.DayCount == 31,
                    LunarMonthNaYinFiveElements = monthCycle.Sound.GetName(),
                },
                CalendarDay = new CalendarDay
                {
                    CurrentDay = dt.Day,
                    DayOfMonth = dt.Day,
                    LunarDay = lunarDay.Day,
                    LunarDayText = lunarDayText,
                    DayType = holidayHelper.GetDayType(dt),
                    Holiday = holidays,
                    LunarHoliday = lunarHoliday,
                    LunarHolidayShortName = lunarHolidayShortName,
                    SolarHoliday = solarHoliday,
                    SolarHolidayShortName = solarHolidayShortName,
                    WeekDayHoliday = weekDayHoliday,
                    WeekDayHolidayShortName = weekDayHolidayShortName,
                    SolarTerm = termDay.DayIndex == 0 ? currentTerm.GetName() : string.Empty,
                    SolarTermDays = $"{currentTerm.GetName()} 第{termDay.DayIndex + 1}天(距\"{nextTerm.GetName()}\"还有{daysToNextTerm}天)",
                    LunarConstellation = constellation.GetStart(lunarDay).ToString(),
                    SolarConstellation = constellationInfo.SolarConstellation,
                    SolarPalace = constellationInfo.SolarPalace,
                    SolarPlanet = constellationInfo.SolarPlanet,
                    DayOfWeek = dt.DayOfWeek,
                    DayOfWeekText = dt.ToString("ddd"),
                    DayOfYear = solarDay.IndexInYear + 1,
                    WeekOfYear = solarDay.GetSolarWeek(0).IndexInYear + 1,
                    LunarWeekOfYear = GetLunarWeekOfYear(solarDay, lunarYear),
                    LunarDaySexagenary = daySexagenary,
                    LunarDayNaYinFiveElements = dayCycle.Sound.GetName(),
                    Recommends = lunarDay.Recommends.Select(t => t.GetName()).ToList(),
                    Avoids = lunarDay.Avoids.Select(t => t.GetName()).ToList(),
                }
            };
        }

        private static string FormatLunarYearText(int year)
        {
            string num = year.ToString();
            char[] chars = new char[num.Length];
            for (int i = 0; i < num.Length; i++)
            {
                chars[i] = num[i] is >= '0' and <= '9' ? ChineseNumber[num[i] - '0'] : num[i];
            }
            return new string(chars);
        }

        private static List<string> BuildHolidayList(
            KeyValuePair<string, string> lunarHoliday,
            KeyValuePair<string, string> solarHoliday,
            string weekDayHoliday)
        {
            List<string> holidays = new List<string>();
            if (!string.IsNullOrEmpty(lunarHoliday.Value))
            {
                holidays.AddRange(lunarHoliday.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries));
            }
            if (!string.IsNullOrEmpty(solarHoliday.Value))
            {
                holidays.AddRange(solarHoliday.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries));
            }
            if (!string.IsNullOrEmpty(weekDayHoliday))
            {
                holidays.Add(weekDayHoliday);
            }
            return holidays;
        }

        private static int GetLunarWeekOfYear(SolarDay solarDay, LunarYear lunarYear)
        {
            SolarDay firstSolarDay = lunarYear.FirstMonth.FirstDay.GetSolarDay();
            int offsetDays = solarDay.Subtract(firstSolarDay);
            int firstDayOffset = (firstSolarDay.Week.Index + 6) % 7; // Monday = 0
            return (offsetDays + firstDayOffset) / 7 + 1;
        }
    }
}
