using System.ComponentModel;

namespace Snow.Calendar.Common.Model
{
    /// <summary>
    /// 日类型
    /// </summary>
    public enum DayType
    {
        /// <summary>
        /// 工作日
        /// </summary>
        [Description("工作日")]
        Workday = 1,

        /// <summary>
        /// 周末
        /// </summary>
        [Description("周末")]
        Weekend,

        /// <summary>
        /// 法定放假日
        /// </summary>
        [Description("法定放假日")]
        Holiday = 3,

        /// <summary>
        /// 调休补班日
        /// </summary>
        [Description("调休补班日")]
        CompensationWork = 5
    }
}