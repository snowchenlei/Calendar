using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Snow.Calendar.Desktop.Models;

namespace Snow.Calendar.Desktop.Services;

/// <summary>
/// 从 GitHub Raw 同步年度法定放假日（holiday.json）与调休补班日（workday.json）配置。
/// 两个文件作为一个批次校验并原子落盘，成功后触发内存配置热刷新。
/// </summary>
public sealed class HolidaySyncService : IDisposable
{
    public const string DefaultBaseUrl = "https://raw.githubusercontent.com/snowchenlei/Calendar/main/src/Config/";

    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(15);
    private static readonly JsonSerializerOptions MetaJsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly OfflineResource _resource;
    private readonly string _currentAppVersion;
    private readonly HttpClient _httpClient;
    private readonly SemaphoreSlim _syncGate = new(1, 1);
    private bool _disposed;

    public event Action<HolidaySyncResult>? SyncStateChanged;

    public HolidaySyncService(OfflineResource resource, string currentAppVersion)
    {
        _resource = resource;
        _currentAppVersion = currentAppVersion;

        _httpClient = new HttpClient();
        _httpClient.DefaultRequestHeaders.UserAgent.Add(
            new ProductInfoHeaderValue("Snow.Calendar.Desktop", currentAppVersion));
        _httpClient.DefaultRequestHeaders.Accept.Add(
            new MediaTypeWithQualityHeaderValue("application/json"));

        HolidaySyncMeta? meta = OfflineResource.TryReadSyncMeta(_resource.CacheConfigDirectory);
        LastCheckedUtc = meta?.LastCheckedUtc;
        LastUpdatedUtc = meta?.LastUpdatedUtc;
    }

    public HolidaySyncResult? LastResult { get; private set; }

    public DateTimeOffset? LastCheckedUtc { get; private set; }

    public DateTimeOffset? LastUpdatedUtc { get; private set; }

    public async Task<HolidaySyncResult> SyncAsync(CancellationToken cancellationToken = default)
    {
        await _syncGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            DateTimeOffset checkedAtUtc = DateTimeOffset.UtcNow;
            HolidaySyncMeta existingMeta = OfflineResource.TryReadSyncMeta(_resource.CacheConfigDirectory)
                ?? new HolidaySyncMeta();

            // 批次拉取并校验两个文件；任一失败都会直接抛出，保持现有本地缓存和内存状态不变。
            FetchedSchedule holidayFetch = await FetchAndValidateAsync(
                OfflineResource.HolidayFileName,
                existingMeta,
                cancellationToken).ConfigureAwait(false);

            FetchedSchedule workdayFetch = await FetchAndValidateAsync(
                OfflineResource.WorkdayFileName,
                existingMeta,
                cancellationToken).ConfigureAwait(false);

            Directory.CreateDirectory(_resource.CacheConfigDirectory);

            List<string> updatedFiles = [];
            bool holidayContentChanged = holidayFetch.IsModified
                && !string.Equals(
                    holidayFetch.Sha256,
                    _resource.GetActiveSha256(OfflineResource.HolidayFileName),
                    StringComparison.OrdinalIgnoreCase);
            bool workdayContentChanged = workdayFetch.IsModified
                && !string.Equals(
                    workdayFetch.Sha256,
                    _resource.GetActiveSha256(OfflineResource.WorkdayFileName),
                    StringComparison.OrdinalIgnoreCase);

            if (holidayContentChanged)
            {
                updatedFiles.Add(OfflineResource.HolidayFileName);
            }

            if (workdayContentChanged)
            {
                updatedFiles.Add(OfflineResource.WorkdayFileName);
            }

            // 仅当收到新字节（200 OK）且本地缓存缺失、未激活或内容变化时写入文件，避免无谓磁盘写入。
            bool writeHolidayFile = holidayFetch.RawBytes is not null
                && (holidayContentChanged
                    || !_resource.IsCacheActive(OfflineResource.HolidayFileName)
                    || !File.Exists(GetCachePath(OfflineResource.HolidayFileName)));
            bool writeWorkdayFile = workdayFetch.RawBytes is not null
                && (workdayContentChanged
                    || !_resource.IsCacheActive(OfflineResource.WorkdayFileName)
                    || !File.Exists(GetCachePath(OfflineResource.WorkdayFileName)));

            List<(string TempPath, string FinalPath)> pendingMoves = [];
            try
            {
                if (writeHolidayFile)
                {
                    pendingMoves.Add(await WriteTempFileAsync(
                        GetCachePath(OfflineResource.HolidayFileName),
                        holidayFetch.RawBytes!,
                        cancellationToken).ConfigureAwait(false));
                }

                if (writeWorkdayFile)
                {
                    pendingMoves.Add(await WriteTempFileAsync(
                        GetCachePath(OfflineResource.WorkdayFileName),
                        workdayFetch.RawBytes!,
                        cancellationToken).ConfigureAwait(false));
                }

                foreach ((string tempPath, string finalPath) in pendingMoves)
                {
                    File.Move(tempPath, finalPath, overwrite: true);
                }
            }
            catch
            {
                foreach ((string tempPath, _) in pendingMoves)
                {
                    TryDeleteFile(tempPath);
                }

                throw;
            }

            bool anyScheduleUpdated = updatedFiles.Count > 0;
            DateTimeOffset? lastUpdatedUtc = anyScheduleUpdated
                ? checkedAtUtc
                : existingMeta.LastUpdatedUtc;

            HolidaySyncMeta nextMeta = new()
            {
                AppVersion = _currentAppVersion,
                LastCheckedUtc = checkedAtUtc,
                LastUpdatedUtc = lastUpdatedUtc,
                Files = new Dictionary<string, HolidaySyncFileMeta>(StringComparer.OrdinalIgnoreCase)
                {
                    [OfflineResource.HolidayFileName] = BuildFileMeta(
                        holidayFetch,
                        existingMeta,
                        OfflineResource.HolidayFileName,
                        holidayContentChanged,
                        checkedAtUtc),
                    [OfflineResource.WorkdayFileName] = BuildFileMeta(
                        workdayFetch,
                        existingMeta,
                        OfflineResource.WorkdayFileName,
                        workdayContentChanged,
                        checkedAtUtc)
                }
            };

            string metaPath = GetCachePath(OfflineResource.SyncMetaFileName);
            byte[] metaBytes = JsonSerializer.SerializeToUtf8Bytes(nextMeta, MetaJsonOptions);
            (string metaTempPath, string metaFinalPath) = await WriteTempFileAsync(
                metaPath,
                metaBytes,
                cancellationToken).ConfigureAwait(false);
            try
            {
                File.Move(metaTempPath, metaFinalPath, overwrite: true);
            }
            catch
            {
                TryDeleteFile(metaTempPath);
                throw;
            }

            if (anyScheduleUpdated)
            {
                _resource.ApplyUpdatedSchedules(
                    holidayFetch.Data,
                    holidayFetch.Sha256,
                    workdayFetch.Data,
                    workdayFetch.Sha256);
            }
            else
            {
                if (writeHolidayFile)
                {
                    _resource.MarkCacheSynchronized(OfflineResource.HolidayFileName, holidayFetch.Sha256);
                }

                if (writeWorkdayFile)
                {
                    _resource.MarkCacheSynchronized(OfflineResource.WorkdayFileName, workdayFetch.Sha256);
                }
            }

            (int? minYear, int? maxYear) = _resource.GetHolidayYearRange();
            HolidaySyncResult result = new()
            {
                Status = anyScheduleUpdated ? HolidaySyncStatus.Updated : HolidaySyncStatus.UpToDate,
                CheckedAtUtc = checkedAtUtc,
                LastUpdatedUtc = lastUpdatedUtc,
                MinYear = minYear,
                MaxYear = maxYear,
                UpdatedFiles = updatedFiles
            };

            LastCheckedUtc = checkedAtUtc;
            LastUpdatedUtc = lastUpdatedUtc;
            LastResult = result;
            SyncStateChanged?.Invoke(result);
            return result;
        }
        finally
        {
            _syncGate.Release();
        }
    }

    private async Task<FetchedSchedule> FetchAndValidateAsync(
        string fileName,
        HolidaySyncMeta existingMeta,
        CancellationToken cancellationToken)
    {
        using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(RequestTimeout);

        string url = DefaultBaseUrl + fileName;
        using HttpRequestMessage request = new(HttpMethod.Get, url);

        string cachePath = GetCachePath(fileName);
        HolidaySyncFileMeta? cachedMeta = null;
        string? cachedDiskSha = null;
        bool canUseConditionalGet =
            _resource.IsCacheActive(fileName)
            && File.Exists(cachePath)
            && existingMeta.Files.TryGetValue(fileName, out cachedMeta)
            && !string.IsNullOrWhiteSpace(cachedMeta.ETag);

        if (canUseConditionalGet && cachedMeta is not null)
        {
            try
            {
                byte[] diskBytes = await File.ReadAllBytesAsync(cachePath, timeoutCts.Token).ConfigureAwait(false);
                cachedDiskSha = OfflineResource.ComputeSha256Hex(diskBytes);
                if (string.Equals(cachedDiskSha, cachedMeta.Sha256, StringComparison.OrdinalIgnoreCase)
                    && EntityTagHeaderValue.TryParse(cachedMeta.ETag, out EntityTagHeaderValue? etag))
                {
                    request.Headers.IfNoneMatch.Add(etag);
                }
                else
                {
                    canUseConditionalGet = false;
                }
            }
            catch
            {
                canUseConditionalGet = false;
            }
        }

        using HttpResponseMessage response = await _httpClient
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token)
            .ConfigureAwait(false);

        if (response.StatusCode == HttpStatusCode.NotModified && canUseConditionalGet)
        {
            byte[] diskBytes = await File.ReadAllBytesAsync(cachePath, timeoutCts.Token).ConfigureAwait(false);
            Dictionary<int, Dictionary<int, int[]>>? cachedData =
                JsonSerializer.Deserialize<Dictionary<int, Dictionary<int, int[]>>>(diskBytes);
            if (!OfflineResource.TryValidateSchedule(cachedData, out string cachedError))
            {
                throw new InvalidDataException($"本地缓存 {fileName} 无效：{cachedError}");
            }

            string? responseEtag = response.Headers.ETag?.ToString() ?? cachedMeta?.ETag;
            return new FetchedSchedule(
                IsModified: false,
                RawBytes: null,
                Data: cachedData!,
                Sha256: cachedDiskSha ?? OfflineResource.ComputeSha256Hex(diskBytes),
                ETag: responseEtag);
        }

        response.EnsureSuccessStatusCode();

        byte[] remoteBytes = await response.Content
            .ReadAsByteArrayAsync(timeoutCts.Token)
            .ConfigureAwait(false);

        Dictionary<int, Dictionary<int, int[]>>? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize<Dictionary<int, Dictionary<int, int[]>>>(remoteBytes);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"{fileName} JSON 解析失败：{ex.Message}", ex);
        }

        if (!OfflineResource.TryValidateSchedule(parsed, out string validationError))
        {
            throw new InvalidDataException($"{fileName} 校验失败：{validationError}");
        }

        return new FetchedSchedule(
            IsModified: true,
            RawBytes: remoteBytes,
            Data: parsed!,
            Sha256: OfflineResource.ComputeSha256Hex(remoteBytes),
            ETag: response.Headers.ETag?.ToString());
    }

    private static HolidaySyncFileMeta BuildFileMeta(
        FetchedSchedule fetch,
        HolidaySyncMeta existingMeta,
        string fileName,
        bool contentChanged,
        DateTimeOffset checkedAtUtc)
    {
        existingMeta.Files.TryGetValue(fileName, out HolidaySyncFileMeta? previous);
        return new HolidaySyncFileMeta
        {
            ETag = fetch.ETag,
            Sha256 = fetch.Sha256,
            MaxYear = OfflineResource.GetMaxYear(fetch.Data),
            LastUpdatedUtc = contentChanged ? checkedAtUtc : (previous?.LastUpdatedUtc ?? checkedAtUtc)
        };
    }

    private string GetCachePath(string fileName) =>
        Path.Combine(_resource.CacheConfigDirectory, fileName);

    private static async Task<(string TempPath, string FinalPath)> WriteTempFileAsync(
        string finalPath,
        byte[] content,
        CancellationToken cancellationToken)
    {
        string tempPath = finalPath + ".tmp";
        await File.WriteAllBytesAsync(tempPath, content, cancellationToken).ConfigureAwait(false);
        return (tempPath, finalPath);
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _httpClient.Dispose();
        _syncGate.Dispose();
    }

    private sealed record FetchedSchedule(
        bool IsModified,
        byte[]? RawBytes,
        Dictionary<int, Dictionary<int, int[]>> Data,
        string Sha256,
        string? ETag);
}
