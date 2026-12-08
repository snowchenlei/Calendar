using Snow.Calendar.Common.Model;
using tyme.culture.star.twentyeight;
using tyme.lunar;
using tyme.solar;

namespace Snow.Calendar.Common
{
    /// <summary>
    /// 星座、生肖与二十八星宿（基于 tyme4net）
    /// </summary>
    public class Constellation
    {
        /// <summary>
        /// 诞生石（按 tyme4net 星座索引 0:白羊 ~ 11:双鱼）
        /// </summary>
        private static readonly string[] BirthStones =
        [
            "钻石", "蓝宝石", "玛瑙", "珍珠", "红宝石", "红条纹玛瑙",
            "蓝宝石", "猫眼石", "黄宝石", "土耳其玉", "紫水晶", "月长石，血石"
        ];

        /// <summary>
        /// 星宫
        /// </summary>
        private static readonly string[] Palaces =
        [
            "始宫", "续宫", "果宫"
        ];

        /// <summary>
        /// 守护行星
        /// </summary>
        private static readonly string[] Planets =
        [
            "火星", "金星", "水星", "月亮", "太阳", "水星",
            "金星", "火星", "木星", "土星", "天王星&土星", "木星&海王星"
        ];

        /// <summary>
        /// 阴历年生肖
        /// </summary>
        public string GetLunarYearAnimal(DateTime time)
        {
            return SolarDay.FromYmd(time.Year, time.Month, time.Day)
                .GetLunarDay()
                .LunarMonth
                .LunarYear
                .SixtyCycle
                .EarthBranch
                .GetZodiac()
                .GetName();
        }

        /// <summary>
        /// 获取指定公历日期的二十八星宿描述
        /// </summary>
        public ConstellationModel GetStart(DateTime date)
        {
            return GetStart(SolarDay.FromYmd(date.Year, date.Month, date.Day).GetLunarDay());
        }

        /// <summary>
        /// 获取指定农历日期的二十八星宿描述（复用已构造的 LunarDay）
        /// </summary>
        public ConstellationModel GetStart(LunarDay lunarDay)
        {
            TwentyEightStar star = lunarDay.TwentyEightStar;
            string name = star.GetName();
            return new ConstellationModel
            {
                ConstellationName = $"{name}宿",
                ConstellationValue = $"{name}{star.SevenStar.GetName()}{star.GetAnimal().GetName()}"
            };
        }

        /// <summary>
        /// 根据指定阳历日期计算星座＆诞生石
        /// </summary>
        /// <param name="date">指定阳历日期</param>
        public ConstellationInfo GetConstellation(DateTime date)
        {
            return GetConstellation(SolarDay.FromYmd(date.Year, date.Month, date.Day));
        }

        /// <summary>
        /// 根据已构造的 SolarDay 计算星座＆诞生石
        /// </summary>
        public ConstellationInfo GetConstellation(SolarDay solarDay)
        {
            tyme.culture.Constellation constellation = solarDay.Constellation;
            int index = constellation.Index;

            return new ConstellationInfo
            {
                SolarConstellation = $"{constellation.GetName()}座",
                SolarBirthStone = BirthStones[index],
                SolarPalace = Palaces[index % 3],
                SolarPlanet = Planets[index]
            };
        }
    }
}
