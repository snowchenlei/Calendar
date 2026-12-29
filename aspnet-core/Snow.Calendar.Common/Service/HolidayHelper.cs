using Snow.Calendar.Common;
using Snow.Calendar.Common.Model;
using tyme.festival;
using tyme.lunar;
using tyme.solar;

namespace Snow.Calendar.Common.Service
{
    /// <summary>
    /// 节假日帮助接口
    /// </summary>
    public interface IHolidayHelper
    {
        /// <summary>
        /// 获取日期类型
        /// </summary>
        /// <param name="day">某个日期</param>
        /// <returns>日期类型</returns>
        DayType GetDayType(DateTime day);

        /// <summary>
        /// 按公历日计算的节日
        /// </summary>
        KeyValuePair<string, string> GetSolarHoliday(DateTime solarDate);

        /// <summary>
        /// 按公历日计算的节日简写
        /// </summary>
        string GetSolarHolidayShortName(DateTime solarDate);

        /// <summary>
        /// 计算中国农历节日
        /// </summary>
        KeyValuePair<string, string> GetLunarHoliday(ChineseCalendarInfo chineseCalendarInfo);

        /// <summary>
        /// 计算中国农历节日（复用已构造的 LunarDay）
        /// </summary>
        KeyValuePair<string, string> GetLunarHoliday(LunarDay lunarDay);

        /// <summary>
        /// 计算中国农历节日简写（复用已构造的 LunarDay）
        /// </summary>
        string GetLunarHolidayShortName(LunarDay lunarDay);

        /// <summary>
        /// 按某月第几周第几日计算的节日
        /// </summary>
        string GetWeekDayHoliday(DateTime solarDate);

        /// <summary>
        /// 按某月第几周第几日计算的节日简写
        /// </summary>
        string GetWeekDayHolidayShortName(DateTime solarDate);
    }

    /// <summary>
    /// 节假日帮助类
    /// </summary>
    public class HolidayHelper : IHolidayHelper
    {
        private readonly Resource _resource;
        private readonly IDayHelper _dayHelper;

        public HolidayHelper(
            Resource resource,
            IDayHelper dayHelper)
        {
            _resource = resource;
            _dayHelper = dayHelper;
        }

        /// <summary>
        /// 获取日期类型
        /// </summary>
        /// <param name="day">某个日期</param>
        /// <returns>日期类型</returns>
        public DayType GetDayType(DateTime day)
        {
            if (IsHoliday(day))
            {
                return DayType.Holiday;
            }
            if (IsCompensationWork(day))
            {
                return DayType.CompensationWork;
            }
            if (_resource.RestDay.Contains(day.DayOfWeek))
            {
                return DayType.Weekend;
            }
            return DayType.Workday;
        }

        /// <summary>
        /// 按公历日计算的节日
        /// </summary>
        public KeyValuePair<string, string> GetSolarHoliday(DateTime solarDate)
        {
            KeyValuePair<string, string> tempStr = _resource.SolarHoliday
                .Where(s => s.Month == solarDate.Month && s.Day == solarDate.Day)
                .Select(s => new KeyValuePair<string, string>(s.HolidayName, s.HolidayAll))
                .FirstOrDefault();
            return tempStr;
        }

        /// <summary>
        /// 按公历日计算的节日简写
        /// </summary>
        public string GetSolarHolidayShortName(DateTime solarDate)
        {
            SolarHoliday? matched = _resource.SolarHoliday
                .FirstOrDefault(s => s.Month == solarDate.Month && s.Day == solarDate.Day);
            return ResolveShortName(matched?.ShortName, matched?.HolidayName);
        }

        /// <summary>
        /// 计算中国农历节日
        /// </summary>
        public KeyValuePair<string, string> GetLunarHoliday(ChineseCalendarInfo chineseCalendarInfo)
        {
            DateTime dt = chineseCalendarInfo.SolarDate;
            return GetLunarHoliday(SolarDay.FromYmd(dt.Year, dt.Month, dt.Day).GetLunarDay());
        }

        /// <summary>
        /// 计算中国农历节日（优先本地配置，未命中时使用 tyme4net 内置传统节日含除夕）
        /// </summary>
        public KeyValuePair<string, string> GetLunarHoliday(LunarDay lunarDay)
        {
            LunarMonth lunarMonth = lunarDay.LunarMonth;
            if (!lunarMonth.IsLeap) // 闰月不计算节日
            {
                LunarHoliday? configured = _resource.LunarHoliday
                    .FirstOrDefault(l => l.Month == lunarMonth.Month && l.Day == lunarDay.Day);
                if (configured != null)
                {
                    return new KeyValuePair<string, string>(configured.HolidayName, configured.HolidayAll);
                }

                LunarFestival? festival = lunarDay.Festival;
                if (festival != null)
                {
                    string name = festival.GetName();
                    return new KeyValuePair<string, string>(name, name);
                }
            }
            return new KeyValuePair<string, string>();
        }

        /// <summary>
        /// 计算中国农历节日简写（优先本地配置，未命中时使用 tyme4net 内置传统节日含除夕）
        /// </summary>
        public string GetLunarHolidayShortName(LunarDay lunarDay)
        {
            LunarMonth lunarMonth = lunarDay.LunarMonth;
            if (!lunarMonth.IsLeap)
            {
                LunarHoliday? configured = _resource.LunarHoliday
                    .FirstOrDefault(l => l.Month == lunarMonth.Month && l.Day == lunarDay.Day);
                if (configured != null)
                {
                    return ResolveShortName(configured.ShortName, configured.HolidayName);
                }

                LunarFestival? festival = lunarDay.Festival;
                if (festival != null)
                {
                    return festival.GetName();
                }
            }
            return string.Empty;
        }

        /// <summary>
        /// 按某月第几周第几日计算的节日
        /// </summary>
        public string GetWeekDayHoliday(DateTime solarDate)
        {
            string tempStr = string.Empty;
            foreach (WeekHoliday wh in _resource.WeekHoliday)
            {
                if (_dayHelper.CompareWeekDayHoliday(solarDate, wh.Month, wh.WeekAtMonth, wh.WeekDay))
                {
                    tempStr = wh.HolidayName;
                    break;
                }
            }
            return tempStr;
        }

        /// <summary>
        /// 按某月第几周第几日计算的节日简写
        /// </summary>
        public string GetWeekDayHolidayShortName(DateTime solarDate)
        {
            foreach (WeekHoliday wh in _resource.WeekHoliday)
            {
                if (_dayHelper.CompareWeekDayHoliday(solarDate, wh.Month, wh.WeekAtMonth, wh.WeekDay))
                {
                    return ResolveShortName(wh.ShortName, wh.HolidayName);
                }
            }
            return string.Empty;
        }

        private static string ResolveShortName(string? shortName, string? fullName)
        {
            if (!string.IsNullOrWhiteSpace(shortName))
            {
                return shortName.Trim();
            }
            return fullName?.Trim() ?? string.Empty;
        }

        /// <summary>
        /// 是否是法定休息日
        /// </summary>
        private bool IsHoliday(DateTime day)
        {
            if (_resource.Holidays.TryGetValue(day.Year, out Dictionary<int, int[]>? months)
                && months.TryGetValue(day.Month, out int[]? days))
            {
                return days.Contains(day.Day);
            }
            return false;
        }

        /// <summary>
        /// 是否是补班
        /// </summary>
        private bool IsCompensationWork(DateTime day)
        {
            if (_resource.Workdays.TryGetValue(day.Year, out Dictionary<int, int[]>? months)
                && months.TryGetValue(day.Month, out int[]? days))
            {
                return days.Contains(day.Day);
            }
            return false;
        }
    }
}
