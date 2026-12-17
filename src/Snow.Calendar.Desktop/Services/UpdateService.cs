using System.Diagnostics;
using System.Net.Http.Headers;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Win32;
using Snow.Calendar.Desktop.Models;

namespace Snow.Calendar.Desktop.Services;

/// <summary>
/// 基于 GitHub Release（latest.json）的桌面端更新检测、下载校验与静默安装调度服务。
/// </summary>
public sealed class UpdateService : IDisposable
{
    public const string DefaultManifestUrl = "https://github.com/snowchenlei/Calendar/releases/latest/download/latest.json";
    public const string ReleasesPageUrl = "https://github.com/snowchenlei/Calendar/releases";

    private const string InnoUninstallSubKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{8F6A1D3E-4C2B-4E91-9A7D-2E8C6F4B1095}_is1";
    private const string InnoUninstallerFileName = "unins000.exe";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;
    private readonly SemaphoreSlim _checkGate = new(1, 1);
    private AppUpdateInfo? _latestCheckResult;
    private bool _disposed;

    public event Action<AppUpdateInfo?>? UpdateStateChanged;

    public UpdateService()
    {
        _httpClient = new HttpClient
        {
            Timeout = TimeSpan.FromMinutes(10)
        };
        _httpClient.DefaultRequestHeaders.UserAgent.Add(
            new ProductInfoHeaderValue("Snow.Calendar.Desktop", GetCurrentVersionString()));
        _httpClient.DefaultRequestHeaders.Accept.Add(
            new MediaTypeWithQualityHeaderValue("application/json"));

        CurrentVersion = GetCurrentVersionString();
        RuntimeId = GetCurrentRuntimeId();
        InstallMode = DetectInstallMode();
    }

    public string CurrentVersion { get; }

    public string RuntimeId { get; }

    public AppInstallMode InstallMode { get; }

    public AppUpdateInfo? LatestCheckResult => _latestCheckResult;

    public bool HasAvailableUpdate => _latestCheckResult?.IsUpdateAvailable == true;

    public async Task<AppUpdateInfo> CheckForUpdatesAsync(CancellationToken cancellationToken = default)
    {
        await _checkGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(15));

            using HttpResponseMessage response = await _httpClient
                .GetAsync(DefaultManifestUrl, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token)
                .ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            await using Stream stream = await response.Content
                .ReadAsStreamAsync(timeoutCts.Token)
                .ConfigureAwait(false);
            UpdateManifest? manifest = await JsonSerializer
                .DeserializeAsync<UpdateManifest>(stream, JsonOptions, timeoutCts.Token)
                .ConfigureAwait(false);

            if (manifest is null || string.IsNullOrWhiteSpace(manifest.Version))
            {
                throw new InvalidDataException("更新清单格式无效或缺少版本号。");
            }

            bool isNewer = IsNewerVersion(manifest.Version, CurrentVersion, out string normalizedLatest);
            UpdateAssetInfo? targetAsset = ResolveTargetAsset(manifest);

            string releaseUrl = IsAllowedHttpsUrl(manifest.ReleaseUrl)
                ? manifest.ReleaseUrl!
                : ReleasesPageUrl;

            AppUpdateInfo info = new()
            {
                CurrentVersion = CurrentVersion,
                LatestVersion = normalizedLatest,
                TagName = string.IsNullOrWhiteSpace(manifest.TagName) ? $"v{normalizedLatest}" : manifest.TagName.Trim(),
                ReleaseUrl = releaseUrl,
                Notes = manifest.Notes?.Trim() ?? string.Empty,
                IsUpdateAvailable = isNewer,
                InstallMode = InstallMode,
                RuntimeId = RuntimeId,
                TargetAsset = targetAsset
            };

            _latestCheckResult = info;
            UpdateStateChanged?.Invoke(info);
            return info;
        }
        finally
        {
            _checkGate.Release();
        }
    }

    public async Task<string> DownloadAssetAsync(
        UpdateAssetInfo asset,
        IProgress<UpdateDownloadProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!IsAllowedHttpsUrl(asset.Url))
        {
            throw new InvalidOperationException("更新包下载地址不是有效的 HTTPS 链接。");
        }

        string safeFileName = Path.GetFileName(asset.FileName);
        if (string.IsNullOrWhiteSpace(safeFileName))
        {
            safeFileName = InstallMode == AppInstallMode.Installed
                ? $"Snow.Calendar-Setup-{RuntimeId}.exe"
                : $"Snow.Calendar-Portable-{RuntimeId}.zip";
        }

        string targetDirectory = InstallMode == AppInstallMode.Installed
            ? GetUpdatesTempDirectory()
            : GetPortableDownloadDirectory();
        Directory.CreateDirectory(targetDirectory);

        if (InstallMode == AppInstallMode.Installed)
        {
            CleanupStaleUpdateFiles(targetDirectory);
        }

        string destinationPath = Path.Combine(targetDirectory, safeFileName);
        string tempPath = destinationPath + ".download";

        try
        {
            using HttpResponseMessage response = await _httpClient
                .GetAsync(asset.Url, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            long? totalBytes = response.Content.Headers.ContentLength ?? (asset.Size > 0 ? asset.Size : null);

            await using (Stream remoteStream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false))
            await using (FileStream fileStream = new(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                byte[] buffer = new byte[81920];
                long totalRead = 0;
                int bytesRead;

                while ((bytesRead = await remoteStream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken).ConfigureAwait(false);
                    totalRead += bytesRead;
                    progress?.Report(new UpdateDownloadProgress(totalRead, totalBytes, IsVerifying: false));
                }

                await fileStream.FlushAsync(cancellationToken).ConfigureAwait(false);
                progress?.Report(new UpdateDownloadProgress(totalRead, totalBytes, IsVerifying: true));
            }

            if (!string.IsNullOrWhiteSpace(asset.Sha256))
            {
                string actualHash = await ComputeSha256Async(tempPath, cancellationToken).ConfigureAwait(false);
                if (!string.Equals(actualHash, asset.Sha256.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException("安装包 SHA256 校验未通过，文件可能已损坏。");
                }
            }

            File.Move(tempPath, destinationPath, overwrite: true);
            return destinationPath;
        }
        catch
        {
            TryDeleteFile(tempPath);
            throw;
        }
    }

    public void LaunchInstallerAndExit(string installerPath, bool launchAtStartup, Action requestAppExit)
    {
        if (!File.Exists(installerPath))
        {
            throw new FileNotFoundException("未找到已下载的安装包。", installerPath);
        }

        string mergeTasksArg = launchAtStartup ? "autostart" : "!autostart";
        string arguments = $"/SILENT /CLOSEAPPLICATIONS /NORESTART /SP- /RESTARTAPP=1 /MERGETASKS=\"{mergeTasksArg}\"";

        ProcessStartInfo startInfo = new()
        {
            FileName = installerPath,
            Arguments = arguments,
            UseShellExecute = true
        };

        Process.Start(startInfo);
        requestAppExit();
    }

    public static void RevealFileInExplorer(string filePath)
    {
        if (!File.Exists(filePath))
        {
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = $"/select,\"{filePath}\"",
            UseShellExecute = true
        });
    }

    public static void OpenUrlInBrowser(string url)
    {
        if (!IsAllowedHttpsUrl(url))
        {
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = url,
            UseShellExecute = true
        });
    }

    public static void CleanupDownloadedUpdates()
    {
        CleanupStaleUpdateFiles(GetUpdatesTempDirectory());
    }

    private UpdateAssetInfo? ResolveTargetAsset(UpdateManifest manifest)
    {
        if (!manifest.Assets.TryGetValue(RuntimeId, out UpdatePlatformAssets? platformAssets))
        {
            return null;
        }

        return InstallMode == AppInstallMode.Installed
            ? platformAssets.Installer
            : platformAssets.Portable ?? platformAssets.Installer;
    }

    private static bool IsNewerVersion(string latestRaw, string currentRaw, out string normalizedLatest)
    {
        normalizedLatest = latestRaw.Trim().TrimStart('v', 'V');

        if (SemVersion.TryParse(latestRaw, out SemVersion latestSemVer)
            && SemVersion.TryParse(currentRaw, out SemVersion currentSemVer))
        {
            normalizedLatest = latestSemVer.ToDisplayString();
            return latestSemVer.CompareTo(currentSemVer) > 0;
        }

        return !string.Equals(normalizedLatest, currentRaw.Trim().TrimStart('v', 'V'), StringComparison.OrdinalIgnoreCase);
    }

    private static string GetCurrentVersionString()
    {
        Assembly assembly = typeof(UpdateService).Assembly;
        string? infoVersion = assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion;

        if (SemVersion.TryParse(infoVersion, out SemVersion parsed))
        {
            return parsed.ToDisplayString();
        }

        Version? assemblyVersion = assembly.GetName().Version;
        if (assemblyVersion is not null)
        {
            return $"{assemblyVersion.Major}.{assemblyVersion.Minor}.{Math.Max(0, assemblyVersion.Build)}";
        }

        return "1.0.0";
    }

    private static string GetCurrentRuntimeId() => RuntimeInformation.ProcessArchitecture switch
    {
        Architecture.Arm64 => "win-arm64",
        Architecture.X86 => "win-x86",
        _ => "win-x64"
    };

    private static AppInstallMode DetectInstallMode()
    {
        string baseDir = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
        if (File.Exists(Path.Combine(baseDir, InnoUninstallerFileName)))
        {
            return AppInstallMode.Installed;
        }

        if (MatchesInnoInstallLocation(Registry.CurrentUser, baseDir)
            || MatchesInnoInstallLocation(Registry.LocalMachine, baseDir))
        {
            return AppInstallMode.Installed;
        }

        return AppInstallMode.Portable;
    }

    private static bool MatchesInnoInstallLocation(RegistryKey root, string currentBaseDir)
    {
        try
        {
            using RegistryKey? key = root.OpenSubKey(InnoUninstallSubKey, writable: false);
            string? installLocation = key?.GetValue("InstallLocation") as string;
            if (string.IsNullOrWhiteSpace(installLocation))
            {
                return false;
            }

            string normalizedInstall = Path.TrimEndingDirectorySeparator(Path.GetFullPath(installLocation));
            string normalizedCurrent = Path.TrimEndingDirectorySeparator(Path.GetFullPath(currentBaseDir));
            return string.Equals(normalizedInstall, normalizedCurrent, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static string GetUpdatesTempDirectory()
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localAppData, "Snow.Calendar", "Updates");
    }

    private static string GetPortableDownloadDirectory()
    {
        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string downloadsDir = Path.Combine(userProfile, "Downloads");
        return Directory.Exists(downloadsDir) ? downloadsDir : GetUpdatesTempDirectory();
    }

    private static void CleanupStaleUpdateFiles(string directory)
    {
        try
        {
            if (!Directory.Exists(directory))
            {
                return;
            }

            foreach (string file in Directory.EnumerateFiles(directory))
            {
                TryDeleteFile(file);
            }
        }
        catch
        {
        }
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

    private static async Task<string> ComputeSha256Async(string filePath, CancellationToken cancellationToken)
    {
        await using FileStream stream = new(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        byte[] hash = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        return Convert.ToHexStringLower(hash);
    }

    private static bool IsAllowedHttpsUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out Uri? uri)
        && string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _httpClient.Dispose();
        _checkGate.Dispose();
    }
}
