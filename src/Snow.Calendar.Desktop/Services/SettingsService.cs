using System.Text.Json;
using System.Text.Json.Serialization;
using Snow.Calendar.Desktop.Models;

namespace Snow.Calendar.Desktop.Services;

/// <summary>
/// 桌面端用户偏好设置加载、即时持久化与变更通知服务。
/// </summary>
public sealed class SettingsService
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _settingsFilePath;
    private AppSettings _current;

    public event Action<AppSettings>? SettingsChanged;

    public SettingsService()
    {
        _settingsFilePath = GetDefaultSettingsFilePath();
        _current = LoadFromDiskOrDefault();
    }

    public AppSettings Current => _current.Clone();

    public void Update(Action<AppSettings> mutate)
    {
        AppSettings next = _current.Clone();
        mutate(next);
        ApplyIfChanged(next);
    }

    public void ResetToDefaults()
    {
        ApplyIfChanged(AppSettings.CreateDefault());
    }

    private void ApplyIfChanged(AppSettings next)
    {
        next.DesktopWidgetOpacity = Math.Clamp(next.DesktopWidgetOpacity, 30, 100);
        next.SubtitleItems = AppSettings.NormalizeSubtitleItems(next.SubtitleItems);
        next.DisabledHolidays = AppSettings.NormalizeDisabledHolidays(next.DisabledHolidays);

        if (_current.ValueEquals(next))
        {
            return;
        }

        _current = next;
        SaveToDiskSafe(_current);
        SettingsChanged?.Invoke(_current.Clone());
    }

    private static string GetDefaultSettingsFilePath()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localAppData, "Snow.Calendar", "settings.json");
    }

    private AppSettings LoadFromDiskOrDefault()
    {
        AppSettings settings = AppSettings.CreateDefault();

        try
        {
            if (!File.Exists(_settingsFilePath))
            {
                return settings;
            }

            using FileStream stream = File.OpenRead(_settingsFilePath);
            using JsonDocument document = JsonDocument.Parse(stream);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return settings;
            }

            JsonElement root = document.RootElement;

            if (TryGetPropertyIgnoreCase(root, nameof(AppSettings.FirstDayOfWeek), out JsonElement firstDayElement)
                && TryParseEnum(firstDayElement, out WeekStartDay firstDay))
            {
                settings.FirstDayOfWeek = firstDay;
            }

            if (TryGetPropertyIgnoreCase(root, nameof(AppSettings.ShowAdjacentMonthDays), out JsonElement showAdjacentElement)
                && showAdjacentElement.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                settings.ShowAdjacentMonthDays = showAdjacentElement.GetBoolean();
            }

            if (TryGetPropertyIgnoreCase(root, nameof(AppSettings.ShowHolidayAdjustments), out JsonElement showAdjustmentsElement)
                && showAdjustmentsElement.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                settings.ShowHolidayAdjustments = showAdjustmentsElement.GetBoolean();
            }

            if (TryGetPropertyIgnoreCase(root, nameof(AppSettings.ShowWeekNumbers), out JsonElement showWeekNumbersElement)
                && showWeekNumbersElement.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                settings.ShowWeekNumbers = showWeekNumbersElement.GetBoolean();
            }

            if (TryGetPropertyIgnoreCase(root, nameof(AppSettings.WeekendRestBadgeMode), out JsonElement weekendRestElement)
                && TryParseEnum(weekendRestElement, out WeekendRestBadgeMode weekendRestMode))
            {
                settings.WeekendRestBadgeMode = weekendRestMode;
            }

            if (TryGetPropertyIgnoreCase(root, nameof(AppSettings.AutoCloseOnFocusLost), out JsonElement autoCloseElement)
                && autoCloseElement.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                settings.AutoCloseOnFocusLost = autoCloseElement.GetBoolean();
            }

            if (TryGetPropertyIgnoreCase(root, nameof(AppSettings.AutoCheckUpdates), out JsonElement autoCheckUpdatesElement)
                && autoCheckUpdatesElement.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                settings.AutoCheckUpdates = autoCheckUpdatesElement.GetBoolean();
            }

            if (TryGetPropertyIgnoreCase(root, nameof(AppSettings.AutoSyncHolidays), out JsonElement autoSyncHolidaysElement)
                && autoSyncHolidaysElement.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                settings.AutoSyncHolidays = autoSyncHolidaysElement.GetBoolean();
            }

            if (TryGetPropertyIgnoreCase(root, nameof(AppSettings.ThemeMode), out JsonElement themeElement)
                && TryParseEnum(themeElement, out AppThemeMode themeMode))
            {
                settings.ThemeMode = themeMode;
            }

            if (TryGetPropertyIgnoreCase(root, nameof(AppSettings.DesktopWidgetEnabled), out JsonElement widgetEnabledElement)
                && widgetEnabledElement.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                settings.DesktopWidgetEnabled = widgetEnabledElement.GetBoolean();
            }

            if (TryGetPropertyIgnoreCase(root, nameof(AppSettings.DesktopWidgetLocked), out JsonElement widgetLockedElement)
                && widgetLockedElement.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                settings.DesktopWidgetLocked = widgetLockedElement.GetBoolean();
            }

            if (TryGetPropertyIgnoreCase(root, nameof(AppSettings.DesktopWidgetAlwaysOnTop), out JsonElement widgetAlwaysOnTopElement)
                && widgetAlwaysOnTopElement.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                settings.DesktopWidgetAlwaysOnTop = widgetAlwaysOnTopElement.GetBoolean();
            }

            if (TryGetPropertyIgnoreCase(root, nameof(AppSettings.DesktopWidgetClickThrough), out JsonElement widgetClickThroughElement)
                && widgetClickThroughElement.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                settings.DesktopWidgetClickThrough = widgetClickThroughElement.GetBoolean();
            }

            if (TryGetPropertyIgnoreCase(root, nameof(AppSettings.DesktopWidgetOpacity), out JsonElement widgetOpacityElement)
                && widgetOpacityElement.ValueKind == JsonValueKind.Number
                && widgetOpacityElement.TryGetInt32(out int widgetOpacity))
            {
                settings.DesktopWidgetOpacity = Math.Clamp(widgetOpacity, 30, 100);
            }

            if (TryGetPropertyIgnoreCase(root, nameof(AppSettings.DesktopWidgetX), out JsonElement widgetXElement)
                && widgetXElement.ValueKind == JsonValueKind.Number
                && widgetXElement.TryGetInt32(out int widgetX))
            {
                settings.DesktopWidgetX = widgetX;
            }

            if (TryGetPropertyIgnoreCase(root, nameof(AppSettings.DesktopWidgetY), out JsonElement widgetYElement)
                && widgetYElement.ValueKind == JsonValueKind.Number
                && widgetYElement.TryGetInt32(out int widgetY))
            {
                settings.DesktopWidgetY = widgetY;
            }

            if (TryGetPropertyIgnoreCase(root, nameof(AppSettings.SubtitleItems), out JsonElement subtitleItemsElement)
                && subtitleItemsElement.ValueKind == JsonValueKind.Array)
            {
                List<SubtitleItemSetting> parsedItems = [];
                foreach (JsonElement itemElement in subtitleItemsElement.EnumerateArray())
                {
                    if (itemElement.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    if (!TryGetPropertyIgnoreCase(itemElement, nameof(SubtitleItemSetting.Kind), out JsonElement kindElement)
                        || !TryParseEnum(kindElement, out SubtitleKind kind))
                    {
                        continue;
                    }

                    bool enabled = true;
                    if (TryGetPropertyIgnoreCase(itemElement, nameof(SubtitleItemSetting.Enabled), out JsonElement enabledElement)
                        && enabledElement.ValueKind is JsonValueKind.True or JsonValueKind.False)
                    {
                        enabled = enabledElement.GetBoolean();
                    }

                    parsedItems.Add(new SubtitleItemSetting
                    {
                        Kind = kind,
                        Enabled = enabled
                    });
                }

                settings.SubtitleItems = AppSettings.NormalizeSubtitleItems(parsedItems);
            }

            if (TryGetPropertyIgnoreCase(root, nameof(AppSettings.DisabledHolidays), out JsonElement disabledElement)
                && disabledElement.ValueKind == JsonValueKind.Object)
            {
                Dictionary<SubtitleKind, List<string>> parsedDisabled = [];
                foreach (JsonProperty prop in disabledElement.EnumerateObject())
                {
                    if (!Enum.TryParse(prop.Name, ignoreCase: true, out SubtitleKind kind)
                        || !Enum.IsDefined(kind)
                        || prop.Value.ValueKind != JsonValueKind.Array)
                    {
                        continue;
                    }

                    List<string> names = [];
                    foreach (JsonElement nameElement in prop.Value.EnumerateArray())
                    {
                        if (nameElement.ValueKind == JsonValueKind.String)
                        {
                            string? name = nameElement.GetString();
                            if (!string.IsNullOrWhiteSpace(name))
                            {
                                names.Add(name.Trim());
                            }
                        }
                    }

                    if (names.Count > 0)
                    {
                        parsedDisabled[kind] = names;
                    }
                }

                settings.DisabledHolidays = AppSettings.NormalizeDisabledHolidays(parsedDisabled);
            }
        }
        catch
        {
            // 文件缺失、权限受限或 JSON 损坏时静默回退默认值，不阻塞启动。
            return AppSettings.CreateDefault();
        }

        return settings;
    }

    private void SaveToDiskSafe(AppSettings settings)
    {
        try
        {
            string? directory = Path.GetDirectoryName(_settingsFilePath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string tempFilePath = _settingsFilePath + ".tmp";
            string json = JsonSerializer.Serialize(settings, SerializerOptions);
            File.WriteAllText(tempFilePath, json);
            File.Move(tempFilePath, _settingsFilePath, overwrite: true);
        }
        catch
        {
            // 持久化失败不影响内存态生效，避免打断用户交互。
        }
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
