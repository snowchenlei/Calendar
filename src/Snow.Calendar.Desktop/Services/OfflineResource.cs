using System.Reflection;
using System.Text.Json;
using Snow.Calendar.Common;
using Snow.Calendar.Common.Model;

namespace Snow.Calendar.Desktop.Services;

/// <summary>
/// 桌面端离线优先配置资源：优先读取本地 Config 目录的可覆盖副本，缺失时回退到程序集内嵌资源。
/// </summary>
public sealed class OfflineResource : Resource
{
    private const string EmbeddedPrefix = "Snow.Calendar.Desktop.Config.";

    private readonly string _localConfigDirectory;
    private readonly Assembly _assembly;

    private readonly Lazy<Dictionary<int, Dictionary<int, int[]>>> _holidays;
    private readonly Lazy<Dictionary<int, Dictionary<int, int[]>>> _workdays;
    private readonly Lazy<SolarHoliday[]> _solarHolidays;
    private readonly Lazy<LunarHoliday[]> _lunarHolidays;
    private readonly Lazy<WeekHoliday[]> _weekHolidays;

    public OfflineResource()
        : this(Path.Combine(AppContext.BaseDirectory, "Config"), typeof(OfflineResource).Assembly)
    {
    }

    public OfflineResource(string localConfigDirectory, Assembly assembly)
    {
        _localConfigDirectory = localConfigDirectory;
        _assembly = assembly;

        _holidays = new Lazy<Dictionary<int, Dictionary<int, int[]>>>(() =>
            Load<Dictionary<int, Dictionary<int, int[]>>>("holiday.json") ?? []);
        _workdays = new Lazy<Dictionary<int, Dictionary<int, int[]>>>(() =>
            Load<Dictionary<int, Dictionary<int, int[]>>>("workday.json") ?? []);
        _solarHolidays = new Lazy<SolarHoliday[]>(() =>
            Load<SolarHoliday[]>("solarHoliday.json") ?? []);
        _lunarHolidays = new Lazy<LunarHoliday[]>(() =>
            Load<LunarHoliday[]>("lunarHoliday.json") ?? []);
        _weekHolidays = new Lazy<WeekHoliday[]>(() =>
            Load<WeekHoliday[]>("weekHoliday.json") ?? []);
    }

    public override Dictionary<int, Dictionary<int, int[]>> Holidays => _holidays.Value;

    public override Dictionary<int, Dictionary<int, int[]>> Workdays => _workdays.Value;

    public override SolarHoliday[] SolarHoliday => _solarHolidays.Value;

    public override LunarHoliday[] LunarHoliday => _lunarHolidays.Value;

    public override WeekHoliday[] WeekHoliday => _weekHolidays.Value;

    private T? Load<T>(string fileName)
    {
        string localPath = Path.Combine(_localConfigDirectory, fileName);
        if (File.Exists(localPath))
        {
            using FileStream stream = File.OpenRead(localPath);
            return JsonSerializer.Deserialize<T>(stream);
        }

        string resourceName = EmbeddedPrefix + fileName;
        using Stream? embeddedStream = _assembly.GetManifestResourceStream(resourceName);
        if (embeddedStream is null)
        {
            return default;
        }

        return JsonSerializer.Deserialize<T>(embeddedStream);
    }
}
