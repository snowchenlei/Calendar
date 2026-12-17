using System.Runtime.InteropServices;
using Microsoft.Win32;
using Snow.Calendar.Desktop.Interop;
using Windows.UI.ViewManagement;

namespace Snow.Calendar.Desktop.Services;

/// <summary>
/// 基于 Win32 Shell_NotifyIconW 的系统托盘图标、主题自适应、右键菜单与单实例唤醒消息服务。
/// </summary>
public sealed class TrayIconService : IDisposable
{
    public const string TrayWindowClassName = "Snow.Calendar.Desktop.TrayMessageWindow";
    public const string WakeUpMessageName = "Snow.Calendar.Desktop.ShowFlyout";

    private const string PersonalizeRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const uint TrayIconId = 1;
    private const uint MenuIdToggle = 1001;
    private const uint MenuIdExit = 1002;
    private const uint MenuIdSettings = 1003;
    private const uint MenuIdToggleWidget = 1004;
    private const uint MenuIdToggleWidgetLock = 1005;
    private const uint MenuIdToggleWidgetClickThrough = 1006;
    private const uint MenuIdToggleWidgetAlwaysOnTop = 1007;

    private readonly NativeMethods.WndProcDelegate _wndProcDelegate;
    private readonly uint _taskbarCreatedMessage;
    private readonly uint _wakeUpMessage;
    private readonly UISettings _uiSettings;

    private IntPtr _hwnd;
    private IntPtr _hIcon;
    private IntPtr _hInstance;
    private bool? _loadedForLightTaskbar;
    private bool _iconAdded;
    private bool _disposed;

    public event Action? LeftClicked;
    public event Action? ToggleRequested;
    public event Action? ShowRequested;
    public event Action? SettingsRequested;
    public event Action? ToggleDesktopWidgetRequested;
    public event Action? ToggleDesktopWidgetLockRequested;
    public event Action? ToggleDesktopWidgetAlwaysOnTopRequested;
    public event Action? ToggleDesktopWidgetClickThroughRequested;
    public event Action? SystemTimeChanged;
    public event Action? ExitRequested;

    public Func<(bool Enabled, bool Locked, bool AlwaysOnTop, bool ClickThrough)>? GetDesktopWidgetState { get; set; }

    public Func<bool>? GetHasAvailableUpdate { get; set; }

    public TrayIconService()
    {
        _wndProcDelegate = WndProc;
        _taskbarCreatedMessage = NativeMethods.RegisterWindowMessageW("TaskbarCreated");
        _wakeUpMessage = NativeMethods.RegisterWindowMessageW(WakeUpMessageName);
        _uiSettings = new UISettings();
        _uiSettings.ColorValuesChanged += OnSystemColorValuesChanged;
    }

    public void Initialize()
    {
        if (_hwnd != IntPtr.Zero)
        {
            return;
        }

        _hInstance = NativeMethods.GetModuleHandleW(null);

        var wndClass = new NativeMethods.WNDCLASSEXW
        {
            cbSize = (uint)Marshal.SizeOf<NativeMethods.WNDCLASSEXW>(),
            lpfnWndProc = _wndProcDelegate,
            hInstance = _hInstance,
            lpszClassName = TrayWindowClassName
        };

        ushort atom = NativeMethods.RegisterClassExW(ref wndClass);
        if (atom == 0)
        {
            throw new InvalidOperationException($"注册托盘消息窗口类失败，错误码: {Marshal.GetLastWin32Error()}");
        }

        _hwnd = NativeMethods.CreateWindowExW(
            0,
            TrayWindowClassName,
            string.Empty,
            0,
            0,
            0,
            0,
            0,
            IntPtr.Zero,
            IntPtr.Zero,
            _hInstance,
            IntPtr.Zero);

        if (_hwnd == IntPtr.Zero)
        {
            throw new InvalidOperationException($"创建托盘消息窗口失败，错误码: {Marshal.GetLastWin32Error()}");
        }

        RefreshTrayIconForCurrentTheme(forceReload: true);
    }

    private void OnSystemColorValuesChanged(UISettings sender, object args)
    {
        if (_disposed || _hwnd == IntPtr.Zero)
        {
            return;
        }

        NativeMethods.PostMessageW(_hwnd, NativeMethods.WM_TRAY_REFRESH_THEME, IntPtr.Zero, IntPtr.Zero);
    }

    private void RefreshTrayIconForCurrentTheme(bool forceReload = false)
    {
        if (_disposed || _hwnd == IntPtr.Zero)
        {
            return;
        }

        bool isLightTaskbar = IsTaskbarLightTheme();
        if (!forceReload && _loadedForLightTaskbar == isLightTaskbar && _hIcon != IntPtr.Zero)
        {
            return;
        }

        IntPtr newIcon = LoadThemeIconHandle(isLightTaskbar);
        if (newIcon == IntPtr.Zero)
        {
            return;
        }

        IntPtr oldIcon = _hIcon;
        _hIcon = newIcon;
        _loadedForLightTaskbar = isLightTaskbar;

        AddOrUpdateTrayIcon();

        if (oldIcon != IntPtr.Zero && oldIcon != newIcon)
        {
            NativeMethods.DestroyIcon(oldIcon);
        }
    }

    private static IntPtr LoadThemeIconHandle(bool isLightTaskbar)
    {
        string preferredFileName = isLightTaskbar ? "CalendarTrayLight.ico" : "CalendarTrayDark.ico";
        string assetsDir = Path.Combine(AppContext.BaseDirectory, "Assets");
        string iconPath = Path.Combine(assetsDir, preferredFileName);

        if (!File.Exists(iconPath))
        {
            iconPath = Path.Combine(assetsDir, "CalendarTray.ico");
        }

        if (!File.Exists(iconPath))
        {
            throw new FileNotFoundException("未找到托盘图标文件。", iconPath);
        }

        int cx = NativeMethods.GetSystemMetrics(NativeMethods.SM_CXSMICON);
        int cy = NativeMethods.GetSystemMetrics(NativeMethods.SM_CYSMICON);

        IntPtr hIcon = NativeMethods.LoadImageW(
            IntPtr.Zero,
            iconPath,
            NativeMethods.IMAGE_ICON,
            cx > 0 ? cx : 16,
            cy > 0 ? cy : 16,
            NativeMethods.LR_LOADFROMFILE);

        if (hIcon == IntPtr.Zero)
        {
            hIcon = NativeMethods.LoadImageW(
                IntPtr.Zero,
                iconPath,
                NativeMethods.IMAGE_ICON,
                0,
                0,
                NativeMethods.LR_LOADFROMFILE | NativeMethods.LR_DEFAULTSIZE);
        }

        return hIcon;
    }

    private static bool IsTaskbarLightTheme()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(PersonalizeRegistryPath);
            if (key is not null)
            {
                if (key.GetValue("SystemUsesLightTheme") is int systemLight)
                {
                    return systemLight != 0;
                }

                if (key.GetValue("AppsUseLightTheme") is int appsLight)
                {
                    return appsLight != 0;
                }
            }
        }
        catch
        {
        }

        return false;
    }

    private void AddOrUpdateTrayIcon()
    {
        if (_hwnd == IntPtr.Zero || _hIcon == IntPtr.Zero)
        {
            return;
        }

        var data = new NativeMethods.NOTIFYICONDATAW
        {
            cbSize = (uint)Marshal.SizeOf<NativeMethods.NOTIFYICONDATAW>(),
            hWnd = _hwnd,
            uID = TrayIconId,
            uFlags = NativeMethods.NIF_MESSAGE | NativeMethods.NIF_ICON | NativeMethods.NIF_TIP,
            uCallbackMessage = NativeMethods.WM_TRAYICON,
            hIcon = _hIcon,
            szTip = string.Empty
        };

        if (!_iconAdded)
        {
            _iconAdded = NativeMethods.Shell_NotifyIconW(NativeMethods.NIM_ADD, ref data);
        }
        else
        {
            NativeMethods.Shell_NotifyIconW(NativeMethods.NIM_MODIFY, ref data);
        }
    }

    private void RemoveTrayIcon()
    {
        if (!_iconAdded || _hwnd == IntPtr.Zero)
        {
            return;
        }

        var data = new NativeMethods.NOTIFYICONDATAW
        {
            cbSize = (uint)Marshal.SizeOf<NativeMethods.NOTIFYICONDATAW>(),
            hWnd = _hwnd,
            uID = TrayIconId
        };

        NativeMethods.Shell_NotifyIconW(NativeMethods.NIM_DELETE, ref data);
        _iconAdded = false;
    }

    private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == _taskbarCreatedMessage && _taskbarCreatedMessage != 0)
        {
            _iconAdded = false;
            RefreshTrayIconForCurrentTheme(forceReload: true);
            return IntPtr.Zero;
        }

        if (msg == _wakeUpMessage && _wakeUpMessage != 0)
        {
            ShowRequested?.Invoke();
            return IntPtr.Zero;
        }

        switch (msg)
        {
            case NativeMethods.WM_TRAYICON:
            {
                int mouseMsg = unchecked((int)(lParam.ToInt64() & 0xFFFF));
                switch (mouseMsg)
                {
                    case NativeMethods.WM_LBUTTONUP:
                        LeftClicked?.Invoke();
                        return IntPtr.Zero;

                    case NativeMethods.WM_RBUTTONUP:
                    case NativeMethods.WM_CONTEXTMENU:
                        ShowContextMenu();
                        return IntPtr.Zero;
                }
                break;
            }

            case NativeMethods.WM_SETTINGCHANGE:
            case NativeMethods.WM_THEMECHANGED:
            case NativeMethods.WM_SYSCOLORCHANGE:
            case NativeMethods.WM_TRAY_REFRESH_THEME:
                RefreshTrayIconForCurrentTheme();
                break;

            case NativeMethods.WM_DPICHANGED:
                RefreshTrayIconForCurrentTheme(forceReload: true);
                break;

            case NativeMethods.WM_TIMECHANGE:
            case NativeMethods.WM_POWERBROADCAST:
                SystemTimeChanged?.Invoke();
                break;

            case NativeMethods.WM_DESTROY:
                RemoveTrayIcon();
                break;
        }

        return NativeMethods.DefWindowProcW(hWnd, msg, wParam, lParam);
    }

    private void ShowContextMenu()
    {
        IntPtr hMenu = NativeMethods.CreatePopupMenu();
        if (hMenu == IntPtr.Zero)
        {
            return;
        }

        try
        {
            (bool widgetEnabled, bool widgetLocked, bool widgetAlwaysOnTop, bool widgetClickThrough) =
                GetDesktopWidgetState?.Invoke() ?? (false, false, false, false);

            uint widgetFlag = NativeMethods.MF_STRING | (widgetEnabled ? NativeMethods.MF_CHECKED : NativeMethods.MF_UNCHECKED);
            uint lockFlag = NativeMethods.MF_STRING
                | (widgetLocked ? NativeMethods.MF_CHECKED : NativeMethods.MF_UNCHECKED)
                | (widgetEnabled ? 0u : NativeMethods.MF_GRAYED);
            uint alwaysOnTopFlag = NativeMethods.MF_STRING
                | (widgetAlwaysOnTop ? NativeMethods.MF_CHECKED : NativeMethods.MF_UNCHECKED)
                | (widgetEnabled ? 0u : NativeMethods.MF_GRAYED);
            uint clickThroughFlag = NativeMethods.MF_STRING
                | (widgetClickThrough ? NativeMethods.MF_CHECKED : NativeMethods.MF_UNCHECKED)
                | (widgetEnabled ? 0u : NativeMethods.MF_GRAYED);

            NativeMethods.AppendMenuW(hMenu, NativeMethods.MF_STRING, (UIntPtr)MenuIdToggle, "显示/隐藏日历");
            NativeMethods.AppendMenuW(hMenu, NativeMethods.MF_SEPARATOR, UIntPtr.Zero, string.Empty);
            NativeMethods.AppendMenuW(hMenu, widgetFlag, (UIntPtr)MenuIdToggleWidget, "桌面挂件");
            NativeMethods.AppendMenuW(hMenu, lockFlag, (UIntPtr)MenuIdToggleWidgetLock, "固定挂件位置");
            NativeMethods.AppendMenuW(hMenu, alwaysOnTopFlag, (UIntPtr)MenuIdToggleWidgetAlwaysOnTop, "挂件始终在最前");
            NativeMethods.AppendMenuW(hMenu, clickThroughFlag, (UIntPtr)MenuIdToggleWidgetClickThrough, "挂件鼠标穿透");
            NativeMethods.AppendMenuW(hMenu, NativeMethods.MF_SEPARATOR, UIntPtr.Zero, string.Empty);
            string settingsMenuLabel = GetHasAvailableUpdate?.Invoke() == true
                ? "设置（发现新版本）"
                : "设置";
            NativeMethods.AppendMenuW(hMenu, NativeMethods.MF_STRING, (UIntPtr)MenuIdSettings, settingsMenuLabel);
            NativeMethods.AppendMenuW(hMenu, NativeMethods.MF_SEPARATOR, UIntPtr.Zero, string.Empty);
            NativeMethods.AppendMenuW(hMenu, NativeMethods.MF_STRING, (UIntPtr)MenuIdExit, "退出");

            NativeMethods.GetCursorPos(out NativeMethods.POINT pt);
            NativeMethods.SetForegroundWindow(_hwnd);

            uint cmd = NativeMethods.TrackPopupMenuEx(
                hMenu,
                NativeMethods.TPM_RETURNCMD | NativeMethods.TPM_RIGHTBUTTON | NativeMethods.TPM_NONOTIFY,
                pt.X,
                pt.Y,
                _hwnd,
                IntPtr.Zero);

            NativeMethods.PostMessageW(_hwnd, NativeMethods.WM_NULL, IntPtr.Zero, IntPtr.Zero);

            if (cmd == MenuIdToggle)
            {
                ToggleRequested?.Invoke();
            }
            else if (cmd == MenuIdToggleWidget)
            {
                ToggleDesktopWidgetRequested?.Invoke();
            }
            else if (cmd == MenuIdToggleWidgetLock)
            {
                ToggleDesktopWidgetLockRequested?.Invoke();
            }
            else if (cmd == MenuIdToggleWidgetAlwaysOnTop)
            {
                ToggleDesktopWidgetAlwaysOnTopRequested?.Invoke();
            }
            else if (cmd == MenuIdToggleWidgetClickThrough)
            {
                ToggleDesktopWidgetClickThroughRequested?.Invoke();
            }
            else if (cmd == MenuIdSettings)
            {
                SettingsRequested?.Invoke();
            }
            else if (cmd == MenuIdExit)
            {
                ExitRequested?.Invoke();
            }
        }
        finally
        {
            NativeMethods.DestroyMenu(hMenu);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _uiSettings.ColorValuesChanged -= OnSystemColorValuesChanged;
        RemoveTrayIcon();

        if (_hIcon != IntPtr.Zero)
        {
            NativeMethods.DestroyIcon(_hIcon);
            _hIcon = IntPtr.Zero;
        }

        if (_hwnd != IntPtr.Zero)
        {
            NativeMethods.DestroyWindow(_hwnd);
            _hwnd = IntPtr.Zero;
        }

        if (_hInstance != IntPtr.Zero)
        {
            NativeMethods.UnregisterClassW(TrayWindowClassName, _hInstance);
            _hInstance = IntPtr.Zero;
        }
    }
}
