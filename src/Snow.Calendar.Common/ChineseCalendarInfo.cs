using System.Globalization;
using System.Text.RegularExpressions;
using tyme.lunar;
using tyme.sixtycycle;
using tyme.solar;

namespace Snow.Calendar.Web.Common
{
    /// <summary>
    /// 中国日历信息实体类（基于 tyme4net）
    /// </summary>
    public sealed class ChineseCalendarInfo
    {
        private static readonly GregorianCalendar Gregorian = new();
        private const string ChineseNumber = "零一二三四五六七八九";

        private static readonly string[] ChineseWeekName =
        [
            "星期天", "星期一", "星期二", "星期三", "星期四", "星期五", "星期六"
        ];

        private DateTime _solarDate;
        private SolarTime _solarTime = null!;
        private SolarDay _solarDay = null!;
        private LunarDay _lunarDay = null!;
        private LunarMonth _lunarMonth = null!;
        private LunarYear _lunarYear = null!;
        private LunarHour _lunarHour = null!;

        public ChineseCalendarInfo()
        {
            Init(DateTime.Now);
        }

        /// <summary>
        /// 从指定的阳历日期创建中国日历信息实体类
        /// </summary>
        /// <param name="date">指定的阳历日期</param>
        public ChineseCalendarInfo(DateTime date)
        {
            Init(date);
        }

        private void Init(DateTime date)
        {
            _solarDate = date;
            _solarTime = SolarTime.FromYmdHms(date.Year, date.Month, date.Day, date.Hour, date.Minute, date.Second);
            _solarDay = _solarTime.SolarDay;
            _lunarDay = _solarDay.GetLunarDay();
            _lunarMonth = _lunarDay.LunarMonth;
            _lunarYear = _lunarMonth.LunarYear;
            _lunarHour = _solarTime.GetLunarHour();
        }

        #region 日历属性

        /// <summary>
        /// 阳历日期
        /// </summary>
        public DateTime SolarDate
        {
            get => _solarDate;
            set
            {
                if (_solarDate.Equals(value))
                {
                    return;
                }

                Init(value);
            }
        }

        /// <summary>
        /// 星期几
        /// </summary>
        public DayOfWeek SolarWeek => SolarDate.DayOfWeek;

        /// <summary>
        /// 星期几文本
        /// </summary>
        public string SolarWeekText => ChineseWeekName[(int)SolarWeek];

        /// <summary>
        /// 阴历年份
        /// </summary>
        public int LunarYear => _lunarYear.Year;

        /// <summary>
        /// 农历当月天数
        /// </summary>
        public int LunarDaysInMonth => _lunarMonth.DayCount;

        /// <summary>
        /// 农历月大月小
        /// </summary>
        public bool IsBiglunarMonth => _lunarMonth.DayCount == 30;

        /// <summary>
        /// 阴历月份（1-12）
        /// </summary>
        public int LunarMonth => _lunarMonth.Month;

        /// <summary>
        /// 阴历月中日期
        /// </summary>
        public int LunarDay => _lunarDay.Day;

        /// <summary>
        /// 是否阳历闰年
        /// </summary>
        public bool IsLeapYear => DateTime.IsLeapYear(SolarDate.Year);

        /// <summary>
        /// 是否阴历闰月
        /// </summary>
        public bool IsLeapLunarMonth => _lunarMonth.IsLeap;

        /// <summary>
        /// 是否阴历闰年
        /// </summary>
        public bool IsLeapLunarYear => _lunarYear.LeapMonth > 0;

        /// <summary>
        /// 农历年中第几周
        /// </summary>
        public int LunarWeekOfYear
        {
            get
            {
                SolarDay firstSolarDay = _lunarYear.FirstMonth.FirstDay.GetSolarDay();
                int offsetDays = _solarDay.Subtract(firstSolarDay);
                int firstDayOffset = (firstSolarDay.Week.Index + 6) % 7; // Monday = 0
                return (offsetDays + firstDayOffset) / 7 + 1;
            }
        }

        /// <summary>
        /// 公历年中第几周
        /// </summary>
        public int WeekOfYear => Gregorian.GetWeekOfYear(SolarDate, CalendarWeekRule.FirstDay, DayOfWeek.Sunday);

        /// <summary>
        /// 当年农历闰月月份（0 表示无闰月）
        /// </summary>
        public int LunarYearLeapMonth => _lunarYear.LeapMonth;

        /// <summary>
        /// 当年公历闰月月份
        /// </summary>
        public int YearLeapMonth => Gregorian.GetLeapMonth(SolarDate.Year);

        /// <summary>
        /// 阴历年干支
        /// </summary>
        public string LunarYearSexagenary => _lunarYear.SixtyCycle.GetName();

        /// <summary>
        /// 阴历月干支
        /// </summary>
        public string LunarMonthSexagenary => _lunarMonth.SixtyCycle.GetName();

        /// <summary>
        /// 阴历日干支
        /// </summary>
        public string LunarDaySexagenary => _lunarDay.SixtyCycle.GetName();

        /// <summary>
        /// 小时干支
        /// </summary>
        public string LunarHourSexagenary => _lunarHour.SixtyCycle.GetName();

        /// <summary>
        /// 年纳音五行
        /// </summary>
        public string LunarYearNaYinFiveElements => _lunarYear.SixtyCycle.Sound.GetName();

        /// <summary>
        /// 月纳音五行
        /// </summary>
        public string LunarMonthNaYinFiveElements => _lunarMonth.SixtyCycle.Sound.GetName();

        /// <summary>
        /// 日纳音五行
        /// </summary>
        public string LunarDayNaYinFiveElements => _lunarDay.SixtyCycle.Sound.GetName();

        /// <summary>
        /// 时纳音五行
        /// </summary>
        public string LunarHourNaYinFiveElements => _lunarHour.SixtyCycle.Sound.GetName();

        /// <summary>
        /// 生肖
        /// </summary>
        public string LunarYearAnimal => _lunarYear.SixtyCycle.EarthBranch.GetZodiac().GetName();

        /// <summary>
        /// 周几
        /// </summary>
        public DayOfWeek DayOfWeek => SolarDate.DayOfWeek;

        /// <summary>
        /// 一年的第几天
        /// </summary>
        public int DayOfYear => SolarDate.DayOfYear;

        /// <summary>
        /// 时辰序号（0-11）
        /// </summary>
        public int LunarHourBranch => _lunarHour.IndexInDay;

        /// <summary>
        /// 时辰地支文本
        /// </summary>
        public string LunarHourText => _lunarHour.SixtyCycle.EarthBranch.GetName();

        #endregion 日历属性

        #region 阴历信息

        /// <summary>
        /// 阴历年文本
        /// </summary>
        public string LunarYearText
        {
            get
            {
                string num = LunarYear.ToString();
                char[] chars = new char[num.Length];
                for (int i = 0; i < num.Length; i++)
                {
                    chars[i] = num[i] is >= '0' and <= '9' ? ChineseNumber[num[i] - '0'] : num[i];
                }
                return new string(chars);
            }
        }

        /// <summary>
        /// 阴历月文本（不含“月”字，如“正”“闰六”“腊”）
        /// </summary>
        public string LunarMonthText => _lunarMonth.GetName().TrimEnd('月');

        /// <summary>
        /// 阴历月中日期文本
        /// </summary>
        public string LunarDayText => _lunarDay.GetName();

        /// <summary>
        /// 阴历文本
        /// </summary>
        public string LunarText => $"{LunarYearText}年{LunarMonthText}月{LunarDayText}";

        #endregion 阴历信息

        #region 阴历转阳历

        /// <summary>
        /// 阴历转阳历
        /// </summary>
        /// <param name="year">阴历年</param>
        /// <param name="month">阴历月</param>
        /// <param name="day">阴历日</param>
        /// <param name="isLeapMonth">是否闰月</param>
        public static DateTime GetDateFromLunarDate(int year, int month, int day, bool isLeapMonth)
        {
            SolarDay solarDay = tyme.lunar.LunarDay.FromYmd(year, isLeapMonth ? -month : month, day).GetSolarDay();
            return new DateTime(solarDay.Year, solarDay.Month, solarDay.Day);
        }

        /// <summary>
        /// 阴历转阳历
        /// </summary>
        public static DateTime GetDateFromLunarDate(DateTime date, bool isLeapMonth)
        {
            return GetDateFromLunarDate(date.Year, date.Month, date.Day, isLeapMonth);
        }

        #endregion 阴历转阳历

        #region 从阴历创建日历

        /// <summary>
        /// 从阴历创建日历实体
        /// </summary>
        public static ChineseCalendarInfo FromLunarDate(int year, int month, int day, bool isLeapMonth)
        {
            DateTime dt = GetDateFromLunarDate(year, month, day, isLeapMonth);
            return new ChineseCalendarInfo(dt);
        }

        /// <summary>
        /// 从阴历创建日历实体
        /// </summary>
        public static ChineseCalendarInfo FromLunarDate(DateTime date, bool isLeapMonth)
        {
            return FromLunarDate(date.Year, date.Month, date.Day, isLeapMonth);
        }

        /// <summary>
        /// 从阴历创建日历实体
        /// </summary>
        /// <param name="date">表示阴历日期的8位数字，例如：20070209</param>
        /// <param name="isLeapMonth">是否闰月</param>
        public static ChineseCalendarInfo FromLunarDate(string date, bool isLeapMonth)
        {
            Match mc = Regex.Match(date, @"^\d{7}(\d)$");
            if (!mc.Success)
            {
                throw new Exception("日期字符串输入有误！");
            }
            DateTime dt = DateTime.Parse($"{date[..4]}-{date.Substring(4, 2)}-{date.Substring(6, 2)}");
            return FromLunarDate(dt, isLeapMonth);
        }

        #endregion 从阴历创建日历
    }
}
