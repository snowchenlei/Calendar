using Microsoft.AspNetCore.Mvc;
using Snow.Calendar.Common;
using Snow.Calendar.Common.Extension;
using Snow.Calendar.Common.Model;
using Snow.Calendar.Common.Service;

namespace Snow.Calendar.Web.Controllers
{
    /// <summary>
    /// 万年历
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    public class DayController : ControllerBase
    {
        private readonly IDateHelper _dateHelper;
        private readonly ChineseCalendarInfo _chineseCalendar;
        private readonly ICalendarService _calendarService;

        public DayController(
            ChineseCalendarInfo chineseCalendar,
            IDateHelper dateHelper,
            ICalendarService calendarService)
        {
            _dateHelper = dateHelper;
            _chineseCalendar = chineseCalendar;
            _calendarService = calendarService;
        }

        /// <summary>
        /// 根据天获取
        /// </summary>
        /// <remarks>
        /// 请求示例：
        /// Get /api/day/days?day=2018-09-23,2018-09-24
        /// </remarks>
        /// <param name="day">,分割的时间串</param>
        /// <response code="200">获取成功</response>
        /// <returns></returns>
        [HttpGet, Route("days"),
         ProducesResponseType(typeof(Response<IEnumerable<CalendarDate>>), 200)]
        public IActionResult Days(string day)
        {
            DateTime[] days = day.ConvertTo(Convert.ToDateTime, maxCount: 366);
            return Ok(new Response<IEnumerable<CalendarDate>>()
            {
                Code = 1,
                Message = "获取成功",
                Data = _calendarService.GetCalendarDates(days)
            });
        }

        /// <summary>
        /// 根据月获取
        /// </summary>
        /// <remarks>
        /// 请求示例：
        /// Get /api/day/months?month=2018-08-23,2018-09-24
        /// </remarks>
        /// <param name="month">,分割的时间串</param>
        /// <response code="200">获取成功</response>
        /// <returns></returns>
        [HttpGet, Route("months"),
         ProducesResponseType(typeof(Response<IEnumerable<CalendarDate>>), 200)]
        public IActionResult Months(string month)
        {
            DateTime[] months = month.ConvertTo(Convert.ToDateTime, maxCount: 24);
            IEnumerable<DateTime> days = _dateHelper.GetDatesByMonths(months);
            return Ok(new Response<IEnumerable<CalendarDate>>()
            {
                Code = 1,
                Message = "获取成功",
                Data = _calendarService.GetCalendarDates(days)
            });
        }

        /// <summary>
        /// 转农历
        /// </summary>
        /// <remarks>
        /// 请求示例：
        /// Get /api/day/to_lunar?day=2018-08-23
        /// </remarks>
        /// <param name="day">阳历日期</param>
        /// <returns></returns>
        [HttpGet, Route("to_lunar")]
        public IActionResult Lunar(string day)
        {
            DateTime date = _dateHelper.GetDate(day);
            _chineseCalendar.SolarDate = date;
            return Ok(new Response<string>()
            {
                Code = 1,
                Message = "获取成功",
                Data = _chineseCalendar.LunarText
            });
        }
    }
}