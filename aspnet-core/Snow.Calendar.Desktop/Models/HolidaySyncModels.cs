using System.Text.Json.Serialization;

namespace Snow.Calendar.Desktop.Models;

/// <summary>
/// 单个已同步节假日配置文件的本地元数据。
/// </summary>
public sealed class HolidaySyncFileMeta
{
    [JsonPropertyName("etag")]
    public string? ETag { get; set; }

    [JsonPropertyName("sha256")]
    public string Sha256 { get; set; } = string.Empty;

    [JsonPropertyName("maxYear")]
    public int MaxYear { get; set; }

    [JsonPropertyName("lastUpdatedUtc")]
    public DateTimeOffset? LastUpdatedUtc { get; set; }
}

/// <summary>
/// 缓存在 %LocalAppData%\Snow.Calendar\Config\sync-meta.json 中的同步元数据。
/// </summary>
public sealed class HolidaySyncMeta
{
    [JsonPropertyName("appVersion")]
    public string AppVersion { get; set; } = string.Empty;

    [JsonPropertyName("lastCheckedUtc")]
    public DateTimeOffset? LastCheckedUtc { get; set; }

    [JsonPropertyName("lastUpdatedUtc")]
    public DateTimeOffset? LastUpdatedUtc { get; set; }

    [JsonPropertyName("files")]
    public Dictionary<string, HolidaySyncFileMeta> Files { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// 一次远程节假日数据同步的结果状态。
/// </summary>
public enum HolidaySyncStatus
{
    UpToDate,
    Updated
}

/// <summary>
/// 一次远程节假日数据同步完成后的结果快照。
/// </summary>
public sealed class HolidaySyncResult
{
    public required HolidaySyncStatus Status { get; init; }

    public required DateTimeOffset CheckedAtUtc { get; init; }

    public DateTimeOffset? LastUpdatedUtc { get; init; }

    public int? MinYear { get; init; }

    public int? MaxYear { get; init; }

    public IReadOnlyList<string> UpdatedFiles { get; init; } = [];
}
