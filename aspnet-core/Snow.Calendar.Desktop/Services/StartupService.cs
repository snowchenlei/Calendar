using Microsoft.Win32;

namespace Snow.Calendar.Desktop.Services;

/// <summary>
/// 基于当前用户注册表（HKCU\...\Run）的 Windows 开机自启动管理服务。
/// 与 Inno Setup 安装包共用同一键值名，确保安装向导、任务管理器与应用内设置状态一致。
/// </summary>
public sealed class StartupService
{
    public const string RunRegistryKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupApprovedKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    public const string RegistryValueName = "Snow.Calendar.Desktop";

    /// <summary>
    /// 查询当前用户下是否已启用开机自启动（同时兼容任务管理器中的启用/禁用状态）。
    /// </summary>
    public bool IsEnabled()
    {
        try
        {
            using RegistryKey? runKey = Registry.CurrentUser.OpenSubKey(RunRegistryKeyPath, writable: false);
            string? command = runKey?.GetValue(RegistryValueName) as string;
            if (string.IsNullOrWhiteSpace(command))
            {
                return false;
            }

            return !IsDisabledByTaskManager();
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 开启或关闭开机自启动。
    /// </summary>
    public bool TrySetEnabled(bool enabled)
    {
        try
        {
            if (enabled)
            {
                string? exePath = Environment.ProcessPath;
                if (string.IsNullOrWhiteSpace(exePath))
                {
                    return false;
                }

                using RegistryKey? runKey = Registry.CurrentUser.CreateSubKey(RunRegistryKeyPath, writable: true);
                if (runKey is null)
                {
                    return false;
                }

                runKey.SetValue(RegistryValueName, FormatCommand(exePath), RegistryValueKind.String);
                ClearTaskManagerDisabledState();
                return true;
            }

            using (RegistryKey? runKey = Registry.CurrentUser.OpenSubKey(RunRegistryKeyPath, writable: true))
            {
                runKey?.DeleteValue(RegistryValueName, throwOnMissingValue: false);
            }

            ClearTaskManagerDisabledState();
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 若注册表中已配置自启动，但当前可执行文件路径已变化（如更换安装目录后），则静默同步为最新路径。
    /// </summary>
    public void SyncExecutablePathIfEnabled()
    {
        try
        {
            string? exePath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exePath))
            {
                return;
            }

            using RegistryKey? runKey = Registry.CurrentUser.OpenSubKey(RunRegistryKeyPath, writable: true);
            string? existingCommand = runKey?.GetValue(RegistryValueName) as string;
            if (string.IsNullOrWhiteSpace(existingCommand))
            {
                return;
            }

            string expectedCommand = FormatCommand(exePath);
            if (!string.Equals(existingCommand.Trim(), expectedCommand, StringComparison.OrdinalIgnoreCase))
            {
                runKey!.SetValue(RegistryValueName, expectedCommand, RegistryValueKind.String);
            }
        }
        catch
        {
            // 路径自愈失败不影响应用正常启动。
        }
    }

    private static string FormatCommand(string exePath) => $"\"{exePath}\"";

    private static bool IsDisabledByTaskManager()
    {
        try
        {
            using RegistryKey? approvedKey = Registry.CurrentUser.OpenSubKey(StartupApprovedKeyPath, writable: false);
            if (approvedKey?.GetValue(RegistryValueName) is byte[] data && data.Length > 0)
            {
                // Windows StartupApproved 首字节：偶数（如 0x02/0x06）表示启用，奇数（如 0x03/0x07）表示在任务管理器中被禁用。
                return (data[0] & 0x01) != 0;
            }
        }
        catch
        {
        }

        return false;
    }

    private static void ClearTaskManagerDisabledState()
    {
        try
        {
            using RegistryKey? approvedKey = Registry.CurrentUser.OpenSubKey(StartupApprovedKeyPath, writable: true);
            approvedKey?.DeleteValue(RegistryValueName, throwOnMissingValue: false);
        }
        catch
        {
        }
    }
}
