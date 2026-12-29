namespace Snow.Calendar.Common.Model
{
    /// <summary>
    /// 按某月第几个星期几
    /// </summary>
    public class WeekHoliday
    {
        public int Month { get; set; }
        public int WeekAtMonth { get; set; }
        public int WeekDay { get; set; }
        public string HolidayName { get; set; }
        public string? ShortName { get; set; }
        public bool DefaultEnabled { get; set; } = true;
    }
}