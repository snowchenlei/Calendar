using Snow.Calendar.Common.Model;

namespace Snow.Calendar.Common.Service
{
    /// <summary>
    /// 日期帮助类
    /// </summary>
    public abstract class IDateHelper
    {
        /// <summary>
        /// 获取日期
        /// </summary>
        /// <param name="str"></param>
        /// <returns></returns>
        public abstract DateTime GetDate(string str);

        /// <summary>
        /// 获取月的日期
        /// </summary>
        /// <param name="year">年份</param>
        /// <param name="month">月份</param>
        /// <returns>某年某月的所有日期</returns>
        public abstract IEnumerable<DateTime> GetDatesByMonth(int year, int month);

        /// <summary>
        /// 批量获取多个月份的所有日期
        /// </summary>
        /// <param name="months">月份列表</param>
        /// <returns>所有日期</returns>
        public abstract IEnumerable<DateTime> GetDatesByMonths(IEnumerable<DateTime> months);

        /// <summary>
        /// 获取年日期
        /// </summary>
        /// <param name="year">年份</param>
        /// <returns>某年的所有日期</returns>
        public abstract IEnumerable<DateTime> GetDatesByYear(int year);

        /// <summary>
        /// 获取节日
        /// </summary>
        /// <param name="calendarDate">万年历日期</param>
        /// <returns></returns>
        public abstract IEnumerable<string> GetHoliday(CalendarDate calendarDate);
    }

    /// <summary>
    /// 日期帮助类
    /// </summary>
    public class DateHelper : IDateHelper
    {
        /// <summary>
        /// 获取日期
        /// </summary>
        /// <param name="str"></param>
        /// <returns></returns>
        public override DateTime GetDate(string str)
        {
            if (!DateTime.TryParse(str, out var date))
            {
                throw new UserFriendlyException("非法的日期类型");
            }

            return date;
        }

        /// <summary>
        /// 获取年日期
        /// </summary>
        /// <param name="year">年份</param>
        /// <returns>某年的所有日期</returns>
        public override IEnumerable<DateTime> GetDatesByYear(int year)
        {
            if (year is < 1 or > 9999)
            {
                throw new UserFriendlyException("非法的年份参数");
            }

            List<DateTime> days = new List<DateTime>();
            for (int i = 1; i <= 12; i++)
            {
                days.AddRange(GetDatesByMonth(year, i));
            }

            return days;
        }

        /// <summary>
        /// 获取月的日期
        /// </summary>
        /// <param name="year">年份</param>
        /// <param name="month">月份</param>
        /// <returns>某年某月的所有日期</returns>
        public override IEnumerable<DateTime> GetDatesByMonth(int year, int month)
        {
            if (year is < 1 or > 9999 || month is < 1 or > 12)
            {
                throw new UserFriendlyException("非法的年份或月份参数");
            }

            return GetDatesByMonthIterator(year, month);
        }

        private static IEnumerable<DateTime> GetDatesByMonthIterator(int year, int month)
        {
            for (int i = 1, max = DateTime.DaysInMonth(year, month); i <= max; i++)
            {
                yield return new DateTime(year, month, i);
            }
        }

        /// <summary>
        /// 批量获取多个月份的所有日期
        /// </summary>
        /// <param name="months">月份列表</param>
        /// <returns>所有日期</returns>
        public override IEnumerable<DateTime> GetDatesByMonths(IEnumerable<DateTime> months)
        {
            List<DateTime> days = new List<DateTime>();
            foreach (DateTime m in months)
            {
                days.AddRange(GetDatesByMonth(m.Year, m.Month));
            }
            return days;
        }

        /// <summary>
        /// 获取节日
        /// </summary>
        /// <param name="calendarDate">万年历日期</param>
        /// <returns></returns>
        public override IEnumerable<string> GetHoliday(CalendarDate calendarDate)
        {
            List<string> holidays = new List<string>();
            if (calendarDate.CalendarDay.LunarHoliday.Value != null)
            {
                holidays.AddRange(calendarDate.CalendarDay.LunarHoliday.Value?.Split(' ') ?? []);
            }

            if (calendarDate.CalendarDay.SolarHoliday.Value != null)
            {
                holidays.AddRange(calendarDate.CalendarDay.SolarHoliday.Value?.Split(' ') ?? []);
            }

            if (!String.IsNullOrEmpty(calendarDate.CalendarDay.WeekDayHoliday))
            {
                holidays.Add(calendarDate.CalendarDay.WeekDayHoliday);
            }
            if (holidays.Any())
            {
                holidays = holidays.Where(s => !String.IsNullOrEmpty(s)).ToList();
            }

            return holidays;
        }
    }
}