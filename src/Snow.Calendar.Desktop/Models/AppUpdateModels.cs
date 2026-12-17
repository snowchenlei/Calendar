using System.Text.Json.Serialization;

namespace Snow.Calendar.Desktop.Models;

/// <summary>
/// 当前桌面端的分发运行形态。
/// </summary>
public enum AppInstallMode
{
    Installed,
    Portable
}

/// <summary>
/// GitHub Release 发布的 latest.json 版本清单模型。
/// </summary>
public sealed class UpdateManifest
{
    [JsonPropertyName("version")]
    public string Version { get; set; } = string.Empty;

    [JsonPropertyName("tagName")]
    public string TagName { get; set; } = string.Empty;

    [JsonPropertyName("publishedAt")]
    public string? PublishedAt { get; set; }

    [JsonPropertyName("releaseUrl")]
    public string? ReleaseUrl { get; set; }

    [JsonPropertyName("notes")]
    public string? Notes { get; set; }

    [JsonPropertyName("assets")]
    public Dictionary<string, UpdatePlatformAssets> Assets { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// 单个目标架构下的更新产物集合。
/// </summary>
public sealed class UpdatePlatformAssets
{
    [JsonPropertyName("installer")]
    public UpdateAssetInfo? Installer { get; set; }

    [JsonPropertyName("portable")]
    public UpdateAssetInfo? Portable { get; set; }
}

/// <summary>
/// 单个可下载更新文件元数据。
/// </summary>
public sealed class UpdateAssetInfo
{
    [JsonPropertyName("fileName")]
    public string FileName { get; set; } = string.Empty;

    [JsonPropertyName("url")]
    public string Url { get; set; } = string.Empty;

    [JsonPropertyName("sha256")]
    public string Sha256 { get; set; } = string.Empty;

    [JsonPropertyName("size")]
    public long Size { get; set; }
}

/// <summary>
/// 一次版本检查后整理出的结果模型。
/// </summary>
public sealed class AppUpdateInfo
{
    public required string CurrentVersion { get; init; }

    public required string LatestVersion { get; init; }

    public required string TagName { get; init; }

    public required string ReleaseUrl { get; init; }

    public required string Notes { get; init; }

    public required bool IsUpdateAvailable { get; init; }

    public required AppInstallMode InstallMode { get; init; }

    public required string RuntimeId { get; init; }

    public UpdateAssetInfo? TargetAsset { get; init; }
}

/// <summary>
/// 更新包下载与校验阶段进度。
/// </summary>
public readonly record struct UpdateDownloadProgress(
    long BytesReceived,
    long? TotalBytes,
    bool IsVerifying)
{
    public double? Percentage => TotalBytes is > 0
        ? Math.Clamp((double)BytesReceived / TotalBytes.Value * 100.0, 0.0, 100.0)
        : null;
}

/// <summary>
/// 轻量语义化版本号（支持 Major.Minor.Patch[-Prerelease][+Build]）解析与比较工具。
/// </summary>
public readonly struct SemVersion : IComparable<SemVersion>
{
    private readonly int _major;
    private readonly int _minor;
    private readonly int _patch;
    private readonly string[] _preRelease;

    private SemVersion(int major, int minor, int patch, string[] preRelease)
    {
        _major = major;
        _minor = minor;
        _patch = patch;
        _preRelease = preRelease;
    }

    public static bool TryParse(string? raw, out SemVersion version)
    {
        version = default;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        string normalized = raw.Trim();
        if (normalized.StartsWith('v') || normalized.StartsWith('V'))
        {
            normalized = normalized[1..];
        }

        int plusIndex = normalized.IndexOf('+');
        if (plusIndex >= 0)
        {
            normalized = normalized[..plusIndex];
        }

        if (string.IsNullOrWhiteSpace(normalized))
        {
            return false;
        }

        string[] preRelease = [];
        int dashIndex = normalized.IndexOf('-');
        if (dashIndex >= 0)
        {
            string prePart = normalized[(dashIndex + 1)..];
            if (string.IsNullOrWhiteSpace(prePart))
            {
                return false;
            }

            preRelease = prePart.Split('.', StringSplitOptions.RemoveEmptyEntries);
            normalized = normalized[..dashIndex];
        }

        string[] coreParts = normalized.Split('.');
        if (coreParts.Length is < 2 or > 4)
        {
            return false;
        }

        if (!int.TryParse(coreParts[0], out int major) || major < 0
            || !int.TryParse(coreParts[1], out int minor) || minor < 0)
        {
            return false;
        }

        int patch = 0;
        if (coreParts.Length >= 3 && (!int.TryParse(coreParts[2], out patch) || patch < 0))
        {
            return false;
        }

        version = new SemVersion(major, minor, patch, preRelease);
        return true;
    }

    public int CompareTo(SemVersion other)
    {
        int cmp = _major.CompareTo(other._major);
        if (cmp != 0)
        {
            return cmp;
        }

        cmp = _minor.CompareTo(other._minor);
        if (cmp != 0)
        {
            return cmp;
        }

        cmp = _patch.CompareTo(other._patch);
        if (cmp != 0)
        {
            return cmp;
        }

        bool selfHasPre = _preRelease.Length > 0;
        bool otherHasPre = other._preRelease.Length > 0;
        if (!selfHasPre && !otherHasPre)
        {
            return 0;
        }

        if (!selfHasPre)
        {
            return 1;
        }

        if (!otherHasPre)
        {
            return -1;
        }

        int minLen = Math.Min(_preRelease.Length, other._preRelease.Length);
        for (int i = 0; i < minLen; i++)
        {
            string left = _preRelease[i];
            string right = other._preRelease[i];
            bool leftIsNum = int.TryParse(left, out int leftNum);
            bool rightIsNum = int.TryParse(right, out int rightNum);

            if (leftIsNum && rightIsNum)
            {
                cmp = leftNum.CompareTo(rightNum);
            }
            else if (leftIsNum != rightIsNum)
            {
                cmp = leftIsNum ? -1 : 1;
            }
            else
            {
                cmp = string.Compare(left, right, StringComparison.OrdinalIgnoreCase);
            }

            if (cmp != 0)
            {
                return cmp;
            }
        }

        return _preRelease.Length.CompareTo(other._preRelease.Length);
    }

    public string ToDisplayString()
    {
        string core = $"{_major}.{_minor}.{_patch}";
        return _preRelease.Length > 0
            ? $"{core}-{string.Join('.', _preRelease)}"
            : core;
    }
}
