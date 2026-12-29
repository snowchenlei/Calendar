using Snow.Calendar.Common.Model;
using Snow.Calendar.Desktop.Services;

namespace Snow.Calendar.Desktop.Models;

/// <summary>
/// 节日筛选标签（仅用于管理界面的分类查找，不绑定显示优先级）。
/// </summary>
public enum HolidayFilterTag
{
    Traditional,
    Domestic,
    Western,
    Theme
}

/// <summary>
/// 内置节日在副标题中的显示档位。
/// </summary>
public enum HolidayTier
{
    Hidden,
    Normal,
    Important
}

/// <summary>
/// 汇总自公历、农历、周次配置表的内置节日只读元信息。
/// </summary>
public sealed record BuiltInHolidayInfo(
    string Name,
    string DateHint,
    HolidayFilterTag FilterTag,
    bool DefaultEnabled)
{
    public string FilterTagLabel => GetTagLabel(FilterTag);

    public static string GetTagLabel(HolidayFilterTag tag) => tag switch
    {
        HolidayFilterTag.Traditional => "传统",
        HolidayFilterTag.Domestic => "国内",
        HolidayFilterTag.Western => "西方",
        HolidayFilterTag.Theme => "主题日",
        _ => string.Empty
    };
}

/// <summary>
/// 内置节日目录构建与筛选标签归类工具。
/// </summary>
public static class BuiltInHolidayCatalog
{
    private static readonly HashSet<string> WesternHolidayNames = new(StringComparer.Ordinal)
    {
        "情人节",
        "白色情人节",
        "愚人节",
        "母亲节",
        "父亲节",
        "万圣节",
        "光棍节",
        "感恩节",
        "平安夜",
        "圣诞节"
    };

    private static readonly HashSet<string> DomesticHolidayNames = new(StringComparer.Ordinal)
    {
        "元旦",
        "学雷锋日",
        "三八妇女节",
        "植树节",
        "消费者权益日",
        "五一国际劳动节",
        "五四青年节",
        "五卅运动纪念日",
        "国际儿童节",
        "建党节",
        "建军节",
        "中国男子节",
        "日本宣布无条件投降",
        "中国人民抗日战争胜利纪念日",
        "毛主席逝世纪念日",
        "教师节",
        "九·一八事变纪念日",
        "孔子诞辰",
        "国庆节",
        "辛亥革命纪念日",
        "中国少年先锋队诞辰日",
        "记者节",
        "孙中山诞辰纪念日",
        "一二·九运动纪念日",
        "西安事变纪念日",
        "南京大屠杀死难者国家公祭日",
        "澳门回归日",
        "毛主席诞辰纪念",
        "全国爱耳日",
        "全国交通安全反思日",
        "全国爱眼日",
        "中国人口日",
        "中国儿童慈善活动日",
        "全国土地日",
        "全国助残日"
    };

    public static IReadOnlyList<BuiltInHolidayInfo> Build(OfflineResource resource)
    {
        List<BuiltInHolidayInfo> result = [];
        HashSet<string> seen = new(StringComparer.Ordinal);

        foreach (LunarHoliday item in resource.LunarHoliday)
        {
            string name = item.HolidayName?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(name) || !seen.Add(name))
            {
                continue;
            }

            result.Add(new BuiltInHolidayInfo(
                name,
                $"农历{item.Month}月{item.Day}日",
                HolidayFilterTag.Traditional,
                item.DefaultEnabled));
        }

        // HolidayHelper 在未命中本地配置时会从 tyme4net 补充除夕
        if (seen.Add("除夕"))
        {
            result.Add(new BuiltInHolidayInfo(
                "除夕",
                "腊月末",
                HolidayFilterTag.Traditional,
                DefaultEnabled: true));
        }

        foreach (SolarHoliday item in resource.SolarHoliday)
        {
            string name = item.HolidayName?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(name) || !seen.Add(name))
            {
                continue;
            }

            result.Add(new BuiltInHolidayInfo(
                name,
                $"{item.Month:D2}-{item.Day:D2}",
                ClassifyNonLunarHoliday(name),
                item.DefaultEnabled));
        }

        foreach (WeekHoliday item in resource.WeekHoliday)
        {
            string name = item.HolidayName?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(name) || !seen.Add(name))
            {
                continue;
            }

            string weekdayLabel = item.WeekDay switch
            {
                1 => "周日",
                2 => "周一",
                3 => "周二",
                4 => "周三",
                5 => "周四",
                6 => "周五",
                7 => "周六",
                _ => $"周{item.WeekDay}"
            };

            result.Add(new BuiltInHolidayInfo(
                name,
                $"{item.Month}月第{item.WeekAtMonth}个{weekdayLabel}",
                ClassifyNonLunarHoliday(name),
                item.DefaultEnabled));
        }

        return result;
    }

    public static Dictionary<string, BuiltInHolidayInfo> BuildLookup(OfflineResource resource)
    {
        Dictionary<string, BuiltInHolidayInfo> map = new(StringComparer.Ordinal);
        foreach (BuiltInHolidayInfo info in Build(resource))
        {
            map.TryAdd(info.Name, info);
        }

        return map;
    }

    private static HolidayFilterTag ClassifyNonLunarHoliday(string name)
    {
        if (WesternHolidayNames.Contains(name))
        {
            return HolidayFilterTag.Western;
        }

        if (DomesticHolidayNames.Contains(name))
        {
            return HolidayFilterTag.Domestic;
        }

        return HolidayFilterTag.Theme;
    }
}
