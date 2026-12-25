using System.Text.Json;
using System.Text.Json.Serialization;
using Snow.Calendar.Desktop.Models;

namespace Snow.Calendar.Desktop.Services;

/// <summary>
/// 用户本地自定义副标题/节日规则的加载、原子持久化与变更通知服务。
/// 与 settings.json 解耦，避免恢复默认偏好时误删用户规则。
/// </summary>
public sealed class CustomHolidayService
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _filePath;
    private List<CustomHolidayRule> _rules;

    public event Action? RulesChanged;

    public CustomHolidayService()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        _filePath = Path.Combine(localAppData, "Snow.Calendar", "custom-holidays.json");
        _rules = LoadFromDiskOrEmpty();
    }

    public IReadOnlyList<CustomHolidayRule> Current =>
        _rules.Select(rule => rule.Clone()).ToList();

    public void Add(CustomHolidayRule rule)
    {
        CustomHolidayRule normalized = NormalizeRule(rule);
        if (!normalized.IsValid())
        {
            return;
        }

        if (_rules.Any(r => string.Equals(r.Id, normalized.Id, StringComparison.Ordinal)))
        {
            normalized.Id = Guid.NewGuid().ToString("N");
        }

        _rules.Add(normalized);
        PersistAndNotify();
    }

    public void Update(CustomHolidayRule rule)
    {
        CustomHolidayRule normalized = NormalizeRule(rule);
        if (!normalized.IsValid())
        {
            return;
        }

        int index = _rules.FindIndex(r => string.Equals(r.Id, normalized.Id, StringComparison.Ordinal));
        if (index < 0 || _rules[index].ValueEquals(normalized))
        {
            return;
        }

        _rules[index] = normalized;
        PersistAndNotify();
    }

    public void SetEnabled(string id, bool enabled)
    {
        int index = _rules.FindIndex(r => string.Equals(r.Id, id, StringComparison.Ordinal));
        if (index < 0 || _rules[index].Enabled == enabled)
        {
            return;
        }

        _rules[index].Enabled = enabled;
        PersistAndNotify();
    }

    public void Delete(string id)
    {
        int removed = _rules.RemoveAll(r => string.Equals(r.Id, id, StringComparison.Ordinal));
        if (removed == 0)
        {
            return;
        }

        PersistAndNotify();
    }

    private void PersistAndNotify()
    {
        SaveToDiskSafe(_rules);
        RulesChanged?.Invoke();
    }

    private List<CustomHolidayRule> LoadFromDiskOrEmpty()
    {
        List<CustomHolidayRule> loaded = [];

        try
        {
            if (!File.Exists(_filePath))
            {
                return loaded;
            }

            using FileStream stream = File.OpenRead(_filePath);
            using JsonDocument document = JsonDocument.Parse(stream);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return loaded;
            }

            HashSet<string> seenIds = new(StringComparer.Ordinal);
            foreach (JsonElement element in document.RootElement.EnumerateArray())
            {
                if (element.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                string? name = TryGetString(element, nameof(CustomHolidayRule.Name));
                if (string.IsNullOrWhiteSpace(name))
                {
                    continue;
                }

                CustomHolidayCalendarType calendarType = CustomHolidayCalendarType.Solar;
                if (TryGetPropertyIgnoreCase(element, nameof(CustomHolidayRule.CalendarType), out JsonElement typeElement)
                    && TryParseEnum(typeElement, out CustomHolidayCalendarType parsedType))
                {
                    calendarType = parsedType;
                }

                if (!TryGetInt(element, nameof(CustomHolidayRule.Month), out int month)
                    || !TryGetInt(element, nameof(CustomHolidayRule.Day), out int day)
                    || !CustomHolidayRule.IsValidDate(calendarType, month, day))
                {
                    continue;
                }

                string id = TryGetString(element, nameof(CustomHolidayRule.Id)) ?? string.Empty;
                if (string.IsNullOrWhiteSpace(id) || !seenIds.Add(id))
                {
                    id = Guid.NewGuid().ToString("N");
                    seenIds.Add(id);
                }

                bool enabled = true;
                if (TryGetPropertyIgnoreCase(element, nameof(CustomHolidayRule.Enabled), out JsonElement enabledElement)
                    && enabledElement.ValueKind is JsonValueKind.True or JsonValueKind.False)
                {
                    enabled = enabledElement.GetBoolean();
                }

                bool includeLeapMonth = false;
                if (calendarType == CustomHolidayCalendarType.Lunar
                    && TryGetPropertyIgnoreCase(element, nameof(CustomHolidayRule.IncludeLeapMonth), out JsonElement leapElement)
                    && leapElement.ValueKind is JsonValueKind.True or JsonValueKind.False)
                {
                    includeLeapMonth = leapElement.GetBoolean();
                }

                loaded.Add(new CustomHolidayRule
                {
                    Id = id,
                    Name = name.Trim(),
                    CalendarType = calendarType,
                    Month = month,
                    Day = day,
                    Enabled = enabled,
                    IncludeLeapMonth = includeLeapMonth
                });
            }
        }
        catch
        {
            // 文件缺失、权限受限或 JSON 损坏时静默回退为空规则列表，不阻塞启动。
            return [];
        }

        return loaded;
    }

    private void SaveToDiskSafe(List<CustomHolidayRule> rules)
    {
        try
        {
            string? directory = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string tempFilePath = _filePath + ".tmp";
            string json = JsonSerializer.Serialize(rules, SerializerOptions);
            File.WriteAllText(tempFilePath, json);
            File.Move(tempFilePath, _filePath, overwrite: true);
        }
        catch
        {
            // 持久化失败不影响内存态生效，避免打断用户交互。
        }
    }

    private static CustomHolidayRule NormalizeRule(CustomHolidayRule rule)
    {
        string id = string.IsNullOrWhiteSpace(rule.Id) ? Guid.NewGuid().ToString("N") : rule.Id.Trim();
        return new CustomHolidayRule
        {
            Id = id,
            Name = rule.Name?.Trim() ?? string.Empty,
            CalendarType = Enum.IsDefined(rule.CalendarType) ? rule.CalendarType : CustomHolidayCalendarType.Solar,
            Month = rule.Month,
            Day = rule.Day,
            Enabled = rule.Enabled,
            IncludeLeapMonth = rule.CalendarType == CustomHolidayCalendarType.Lunar && rule.IncludeLeapMonth
        };
    }

    private static bool TryGetPropertyIgnoreCase(JsonElement root, string name, out JsonElement value)
    {
        if (root.TryGetProperty(name, out value))
        {
            return true;
        }

        foreach (JsonProperty property in root.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        value = default;
        return false;
    }

    private static string? TryGetString(JsonElement root, string name) =>
        TryGetPropertyIgnoreCase(root, name, out JsonElement element) && element.ValueKind == JsonValueKind.String
            ? element.GetString()
            : null;

    private static bool TryGetInt(JsonElement root, string name, out int result)
    {
        if (TryGetPropertyIgnoreCase(root, name, out JsonElement element)
            && element.ValueKind == JsonValueKind.Number
            && element.TryGetInt32(out int intValue))
        {
            result = intValue;
            return true;
        }

        result = 0;
        return false;
    }

    private static bool TryParseEnum<TEnum>(JsonElement element, out TEnum result)
        where TEnum : struct, Enum
    {
        if (element.ValueKind == JsonValueKind.String
            && Enum.TryParse(element.GetString(), ignoreCase: true, out TEnum parsedByName)
            && Enum.IsDefined(parsedByName))
        {
            result = parsedByName;
            return true;
        }

        if (element.ValueKind == JsonValueKind.Number
            && element.TryGetInt32(out int intValue))
        {
            TEnum parsedByValue = (TEnum)Enum.ToObject(typeof(TEnum), intValue);
            if (Enum.IsDefined(parsedByValue))
            {
                result = parsedByValue;
                return true;
            }
        }

        result = default;
        return false;
    }
}
