using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Snow.Calendar.Common;
using Snow.Calendar.Common.Model;
using Snow.Calendar.Desktop.Models;

namespace Snow.Calendar.Desktop.Services;

/// <summary>
/// 桌面端离线优先配置资源：
/// 年度调休文件（holiday.json / workday.json）支持“远程缓存 > 程序目录 Config > 程序集内嵌资源”并可热刷新；
/// 文化节日文件继续从本地 Config 或内嵌资源只读加载。
/// </summary>
public sealed class OfflineResource : Resource
{
    public const string HolidayFileName = "holiday.json";
    public const string WorkdayFileName = "workday.json";
    public const string SyncMetaFileName = "sync-meta.json";

    private const string EmbeddedPrefix = "Snow.Calendar.Desktop.Config.";

    private readonly string _cacheConfigDirectory;
    private readonly string _localConfigDirectory;
    private readonly Assembly _assembly;
    private readonly string _currentAppVersion;
    private readonly object _stateLock = new();

    private volatile Dictionary<int, Dictionary<int, int[]>> _holidays;
    private volatile Dictionary<int, Dictionary<int, int[]>> _workdays;
    private readonly Dictionary<string, bool> _cacheActiveByFile = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _activeSha256ByFile = new(StringComparer.OrdinalIgnoreCase);

    private readonly Lazy<SolarHoliday[]> _solarHolidays;
    private readonly Lazy<LunarHoliday[]> _lunarHolidays;
    private readonly Lazy<WeekHoliday[]> _weekHolidays;
    private readonly Lazy<Dictionary<string, bool>> _solarDefaultEnabled;
    private readonly Lazy<Dictionary<string, bool>> _lunarDefaultEnabled;
    private readonly Lazy<Dictionary<string, bool>> _weekDefaultEnabled;

    /// <summary>
    /// 法定放假日或调休补班日配置在运行时完成热更新后触发。
    /// </summary>
    public event Action? HolidaysUpdated;

    public OfflineResource(string currentAppVersion = "1.0.0")
        : this(
            GetDefaultCacheConfigDirectory(),
            Path.Combine(AppContext.BaseDirectory, "Config"),
            typeof(OfflineResource).Assembly,
            currentAppVersion)
    {
    }

    public OfflineResource(
        string cacheConfigDirectory,
        string localConfigDirectory,
        Assembly assembly,
        string currentAppVersion = "1.0.0")
    {
        _cacheConfigDirectory = cacheConfigDirectory;
        _localConfigDirectory = localConfigDirectory;
        _assembly = assembly;
        _currentAppVersion = currentAppVersion;

        HolidaySyncMeta? meta = TryReadSyncMeta(_cacheConfigDirectory);
        _holidays = LoadInitialSchedule(HolidayFileName, meta);
        _workdays = LoadInitialSchedule(WorkdayFileName, meta);

        _solarHolidays = new Lazy<SolarHoliday[]>(() =>
            LoadStatic<SolarHoliday[]>("solarHoliday.json") ?? []);
        _lunarHolidays = new Lazy<LunarHoliday[]>(() =>
            LoadStatic<LunarHoliday[]>("lunarHoliday.json") ?? []);
        _weekHolidays = new Lazy<WeekHoliday[]>(() =>
            LoadStatic<WeekHoliday[]>("weekHoliday.json") ?? []);

        _solarDefaultEnabled = new Lazy<Dictionary<string, bool>>(() =>
            BuildDefaultEnabledMap(_solarHolidays.Value, item => item.HolidayName, item => item.DefaultEnabled));
        _lunarDefaultEnabled = new Lazy<Dictionary<string, bool>>(() =>
            BuildDefaultEnabledMap(_lunarHolidays.Value, item => item.HolidayName, item => item.DefaultEnabled));
        _weekDefaultEnabled = new Lazy<Dictionary<string, bool>>(() =>
            BuildDefaultEnabledMap(_weekHolidays.Value, item => item.HolidayName, item => item.DefaultEnabled));
    }

    public string CacheConfigDirectory => _cacheConfigDirectory;

    public string LocalConfigDirectory => _localConfigDirectory;

    public override Dictionary<int, Dictionary<int, int[]>> Holidays => _holidays;

    public override Dictionary<int, Dictionary<int, int[]>> Workdays => _workdays;

    public override SolarHoliday[] SolarHoliday => _solarHolidays.Value;

    public override LunarHoliday[] LunarHoliday => _lunarHolidays.Value;

    public override WeekHoliday[] WeekHoliday => _weekHolidays.Value;

    /// <summary>
    /// 查询文化节日在系统配置中的默认显示状态；未在配置中显式声明的节日（如内置兜底的除夕）默认显示。
    /// </summary>
    public bool IsHolidayDefaultEnabled(SubtitleKind kind, string? holidayName)
    {
        if (string.IsNullOrWhiteSpace(holidayName))
        {
            return false;
        }

        string trimmed = holidayName.Trim();
        Dictionary<string, bool>? map = kind switch
        {
            SubtitleKind.SolarHoliday => _solarDefaultEnabled.Value,
            SubtitleKind.LunarHoliday => _lunarDefaultEnabled.Value,
            SubtitleKind.WeekHoliday => _weekDefaultEnabled.Value,
            _ => null
        };

        if (map is not null && map.TryGetValue(trimmed, out bool defaultEnabled))
        {
            return defaultEnabled;
        }

        return true;
    }

    private static Dictionary<string, bool> BuildDefaultEnabledMap<T>(
        IEnumerable<T> items,
        Func<T, string?> nameSelector,
        Func<T, bool> defaultEnabledSelector)
    {
        Dictionary<string, bool> map = new(StringComparer.Ordinal);
        foreach (T item in items)
        {
            string? rawName = nameSelector(item);
            if (string.IsNullOrWhiteSpace(rawName))
            {
                continue;
            }

            string name = rawName.Trim();
            map.TryAdd(name, defaultEnabledSelector(item));
        }

        return map;
    }

    public bool IsCacheActive(string fileName)
    {
        lock (_stateLock)
        {
            return _cacheActiveByFile.TryGetValue(fileName, out bool active) && active;
        }
    }

    public string? GetActiveSha256(string fileName)
    {
        lock (_stateLock)
        {
            return _activeSha256ByFile.TryGetValue(fileName, out string? sha) ? sha : null;
        }
    }

    public int GetBundledMaxYear(string fileName)
    {
        (Dictionary<int, Dictionary<int, int[]>>? bundled, _) = TryLoadBundledSchedule(fileName);
        return GetMaxYear(bundled);
    }

    public (int? MinYear, int? MaxYear) GetHolidayYearRange()
    {
        Dictionary<int, Dictionary<int, int[]>> holidays = _holidays;
        Dictionary<int, Dictionary<int, int[]>> workdays = _workdays;

        int? minYear = null;
        int? maxYear = null;

        foreach (int year in holidays.Keys.Concat(workdays.Keys))
        {
            if (minYear is null || year < minYear.Value)
            {
                minYear = year;
            }

            if (maxYear is null || year > maxYear.Value)
            {
                maxYear = year;
            }
        }

        return (minYear, maxYear);
    }

    /// <summary>
    /// 线程安全地原子替换运行时法定放假日与调休补班日配置，并通知订阅窗口刷新。
    /// </summary>
    public void ApplyUpdatedSchedules(
        Dictionary<int, Dictionary<int, int[]>> holidays,
        string holidaysSha256,
        Dictionary<int, Dictionary<int, int[]>> workdays,
        string workdaysSha256)
    {
        lock (_stateLock)
        {
            _holidays = holidays;
            _workdays = workdays;
            _cacheActiveByFile[HolidayFileName] = true;
            _cacheActiveByFile[WorkdayFileName] = true;
            _activeSha256ByFile[HolidayFileName] = holidaysSha256;
            _activeSha256ByFile[WorkdayFileName] = workdaysSha256;
        }

        HolidaysUpdated?.Invoke();
    }

    /// <summary>
    /// 仅更新缓存元数据状态（例如远程内容与当前内存一致但已写入本地缓存）。
    /// </summary>
    public void MarkCacheSynchronized(string fileName, string sha256)
    {
        lock (_stateLock)
        {
            _cacheActiveByFile[fileName] = true;
            _activeSha256ByFile[fileName] = sha256;
        }
    }

    public static string GetDefaultCacheConfigDirectory()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localAppData, "Snow.Calendar", "Config");
    }

    public static HolidaySyncMeta? TryReadSyncMeta(string cacheConfigDirectory)
    {
        try
        {
            string metaPath = Path.Combine(cacheConfigDirectory, SyncMetaFileName);
            if (!File.Exists(metaPath))
            {
                return null;
            }

            using FileStream stream = File.OpenRead(metaPath);
            return JsonSerializer.Deserialize<HolidaySyncMeta>(stream);
        }
        catch
        {
            return null;
        }
    }

    public static bool TryValidateSchedule(
        Dictionary<int, Dictionary<int, int[]>>? schedule,
        out string error)
    {
        if (schedule is null || schedule.Count == 0)
        {
            error = "配置内容为空。";
            return false;
        }

        foreach ((int year, Dictionary<int, int[]>? months) in schedule)
        {
            if (year is < 1900 or > 2200)
            {
                error = $"年份超出支持范围：{year}。";
                return false;
            }

            if (months is null)
            {
                error = $"{year} 年的数据格式无效。";
                return false;
            }

            foreach ((int month, int[]? days) in months)
            {
                if (month is < 1 or > 12)
                {
                    error = $"{year} 年存在无效月份：{month}。";
                    return false;
                }

                if (days is null)
                {
                    error = $"{year}-{month:D2} 的日期列表无效。";
                    return false;
                }

                int maxDay = DateTime.DaysInMonth(year, month);
                foreach (int day in days)
                {
                    if (day < 1 || day > maxDay)
                    {
                        error = $"{year}-{month:D2} 存在无效日期：{day}。";
                        return false;
                    }
                }
            }
        }

        error = string.Empty;
        return true;
    }

    public static int GetMaxYear(Dictionary<int, Dictionary<int, int[]>>? schedule) =>
        schedule is { Count: > 0 } ? schedule.Keys.Max() : 0;

    public static string ComputeSha256Hex(byte[] bytes) =>
        Convert.ToHexStringLower(SHA256.HashData(bytes));

    private Dictionary<int, Dictionary<int, int[]>> LoadInitialSchedule(string fileName, HolidaySyncMeta? meta)
    {
        (Dictionary<int, Dictionary<int, int[]>>? bundledData, string bundledSha) = TryLoadBundledSchedule(fileName);
        (Dictionary<int, Dictionary<int, int[]>>? cachedData, string cachedSha) = TryLoadCachedSchedule(fileName);

        bool useCache = ShouldPreferCache(cachedData, bundledData, meta);

        lock (_stateLock)
        {
            if (useCache && cachedData is not null)
            {
                _cacheActiveByFile[fileName] = true;
                _activeSha256ByFile[fileName] = cachedSha;
                return cachedData;
            }

            _cacheActiveByFile[fileName] = false;
            _activeSha256ByFile[fileName] = bundledSha;
            return bundledData ?? cachedData ?? [];
        }
    }

    private bool ShouldPreferCache(
        Dictionary<int, Dictionary<int, int[]>>? cachedData,
        Dictionary<int, Dictionary<int, int[]>>? bundledData,
        HolidaySyncMeta? meta)
    {
        if (cachedData is null)
        {
            return false;
        }

        if (bundledData is null)
        {
            return true;
        }

        int cachedMaxYear = GetMaxYear(cachedData);
        int bundledMaxYear = GetMaxYear(bundledData);
        if (cachedMaxYear != bundledMaxYear)
        {
            return cachedMaxYear > bundledMaxYear;
        }

        // 最大年份相同时，若应用已升级则优先随包配置（避免旧缓存掩盖新版本修复）。
        if (!string.IsNullOrWhiteSpace(meta?.AppVersion)
            && SemVersion.TryParse(meta.AppVersion, out SemVersion cachedAppVersion)
            && SemVersion.TryParse(_currentAppVersion, out SemVersion currentAppVersion)
            && currentAppVersion.CompareTo(cachedAppVersion) > 0)
        {
            return false;
        }

        return true;
    }

    private (Dictionary<int, Dictionary<int, int[]>>? Data, string Sha256) TryLoadCachedSchedule(string fileName)
    {
        try
        {
            string cachePath = Path.Combine(_cacheConfigDirectory, fileName);
            if (!File.Exists(cachePath))
            {
                return (null, string.Empty);
            }

            byte[] bytes = File.ReadAllBytes(cachePath);
            Dictionary<int, Dictionary<int, int[]>>? parsed =
                JsonSerializer.Deserialize<Dictionary<int, Dictionary<int, int[]>>>(bytes);
            if (!TryValidateSchedule(parsed, out _))
            {
                return (null, string.Empty);
            }

            return (parsed, ComputeSha256Hex(bytes));
        }
        catch
        {
            return (null, string.Empty);
        }
    }

    private (Dictionary<int, Dictionary<int, int[]>>? Data, string Sha256) TryLoadBundledSchedule(string fileName)
    {
        try
        {
            string localPath = Path.Combine(_localConfigDirectory, fileName);
            if (File.Exists(localPath))
            {
                byte[] bytes = File.ReadAllBytes(localPath);
                Dictionary<int, Dictionary<int, int[]>>? parsed =
                    JsonSerializer.Deserialize<Dictionary<int, Dictionary<int, int[]>>>(bytes);
                if (TryValidateSchedule(parsed, out _))
                {
                    return (parsed, ComputeSha256Hex(bytes));
                }
            }
        }
        catch
        {
            // 本地随包文件读取失败时回退程序集内嵌资源。
        }

        try
        {
            string resourceName = EmbeddedPrefix + fileName;
            using Stream? embeddedStream = _assembly.GetManifestResourceStream(resourceName);
            if (embeddedStream is null)
            {
                return (null, string.Empty);
            }

            using MemoryStream ms = new();
            embeddedStream.CopyTo(ms);
            byte[] bytes = ms.ToArray();
            Dictionary<int, Dictionary<int, int[]>>? parsed =
                JsonSerializer.Deserialize<Dictionary<int, Dictionary<int, int[]>>>(bytes);
            if (!TryValidateSchedule(parsed, out _))
            {
                return (null, string.Empty);
            }

            return (parsed, ComputeSha256Hex(bytes));
        }
        catch
        {
            return (null, string.Empty);
        }
    }

    private T? LoadStatic<T>(string fileName)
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
