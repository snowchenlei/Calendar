using tyme.solar;

namespace Snow.Calendar.Common
{
    /// <summary>
    /// 节气类（基于 tyme4net）
    /// </summary>
    public class SolarTerm
    {
        #region 24节气

        /// <summary>
        /// 获取指定公历年的24节气
        /// </summary>
        /// <param name="year">年份</param>
        public Dictionary<DateTime, string> GetSolarTerms(int year)
        {
            Dictionary<DateTime, string> dts = new(24);
            tyme.solar.SolarTerm term = tyme.solar.SolarTerm.FromIndex(year, 1); // 当年小寒起
            for (int i = 0; i < 24; i++)
            {
                SolarDay solarDay = term.GetSolarDay();
                dts[new DateTime(solarDay.Year, solarDay.Month, solarDay.Day)] = term.GetName();
                term = term.Next(1);
            }

            return dts;
        }

        /// <summary>
        /// 获取当日节气（非节气日返回空字符串）
        /// </summary>
        public string GetSolarTerm(DateTime date)
        {
            SolarTermDay termDay = SolarDay.FromYmd(date.Year, date.Month, date.Day).TermDay;
            return termDay.DayIndex == 0 ? termDay.SolarTerm.GetName() : string.Empty;
        }

        /// <summary>
        /// 24节气描述
        /// </summary>
        /// <param name="date">日期</param>
        /// <returns>描述</returns>
        public string GetSolarTermDays(DateTime date)
        {
            SolarDay solarDay = SolarDay.FromYmd(date.Year, date.Month, date.Day);
            SolarTermDay termDay = solarDay.TermDay;
            tyme.solar.SolarTerm currentTerm = termDay.SolarTerm;
            tyme.solar.SolarTerm nextTerm = currentTerm.Next(1);
            int daysToNext = nextTerm.GetSolarDay().Subtract(solarDay);

            return $"{currentTerm.GetName()} 第{termDay.DayIndex + 1}天(距\"{nextTerm.GetName()}\"还有{daysToNext}天)";
        }

        #endregion 24节气
    }
}
