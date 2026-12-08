namespace Snow.Calendar.Common.Extension
{
    /// <summary>
    /// 字符串扩展类
    /// </summary>
    public static class StringExtension
    {
        /// <summary>
        /// 字符串强转数组
        /// </summary>
        /// <typeparam name="T">目标类型</typeparam>
        /// <param name="str">调用源</param>
        /// <param name="converter">转换逻辑</param>
        /// <param name="maxCount">允许的最大元素数量</param>
        /// <returns>目标类型数组</returns>
        public static T[] ConvertTo<T>(this string str, Converter<string, T> converter, int maxCount = 366)
        {
            if (string.IsNullOrWhiteSpace(str))
            {
                throw new UserFriendlyException("输入参数不能为空");
            }

            string[] items = str.Split([','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (items.Length == 0)
            {
                throw new UserFriendlyException("输入参数不能为空");
            }

            if (items.Length > maxCount)
            {
                throw new UserFriendlyException($"单次查询数量不能超过 {maxCount} 个");
            }

            try
            {
                return Array.ConvertAll(items, converter);
            }
            catch (Exception e) when (e is FormatException or OverflowException)
            {
                throw new UserFriendlyException("字符串转换数组失败");
            }
        }
    }
}