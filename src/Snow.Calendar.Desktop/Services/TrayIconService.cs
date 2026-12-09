using System.Runtime.InteropServices;
using Snow.Calendar.Desktop.Interop;

namespace Snow.Calendar.Desktop.Services;

/// <summary>
/// 基于 Win32 Shell_NotifyIconW 的系统托盘图标与右键菜单管理服务。
/// </summary>
public sealed class TrayIconService : IDisposable
{
    private const uint TrayIconId = 1;
    private const uint MenuIdToggle = 1001;
    private const uint MenuIdExit = 1002;

    private readonly string _windowClassName = $"SnowCalendarTrayWindow_{Guid.NewGuid():N}";
    private readonly NativeMethods.WndProcDelegate _wndProcDelegate;
    private readonly uint _taskbarCreatedMessage;

    private IntPtr _hwnd;
    private IntPtr _hIcon;
    private IntPtr _hInstance;
    private bool _iconAdded;
    private bool _disposed;

    public event Action? LeftClicked;
    public event Action? ToggleRequested;
    public event Action? ExitRequested;

    public TrayIconService()
    {
        _wndProcDelegate = WndProc;
        _taskbarCreatedMessage = NativeMethods.RegisterWindowMessageW("TaskbarCreated");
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
            lpszClassName = _windowClassName
        };

        ushort atom = NativeMethods.RegisterClassExW(ref wndClass);
        if (atom == 0)
        {
            throw new InvalidOperationException($"注册托盘消息窗口类失败，错误码: {Marshal.GetLastWin32Error()}");
        }

        _hwnd = NativeMethods.CreateWindowExW(
            0,
            _windowClassName,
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

        LoadTrayIcon();
        AddOrUpdateTrayIcon();
    }

    private void LoadTrayIcon()
    {
        string iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "CalendarTray.ico");
        if (!File.Exists(iconPath))
        {
            throw new FileNotFoundException("未找到托盘图标文件。", iconPath);
        }

        int cx = NativeMethods.GetSystemMetrics(NativeMethods.SM_CXSMICON);
        int cy = NativeMethods.GetSystemMetrics(NativeMethods.SM_CYSMICON);

        _hIcon = NativeMethods.LoadImageW(
            IntPtr.Zero,
            iconPath,
            NativeMethods.IMAGE_ICON,
            cx > 0 ? cx : 16,
            cy > 0 ? cy : 16,
            NativeMethods.LR_LOADFROMFILE);

        if (_hIcon == IntPtr.Zero)
        {
            _hIcon = NativeMethods.LoadImageW(
                IntPtr.Zero,
                iconPath,
                NativeMethods.IMAGE_ICON,
                0,
                0,
                NativeMethods.LR_LOADFROMFILE | NativeMethods.LR_DEFAULTSIZE);
        }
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
            AddOrUpdateTrayIcon();
            return IntPtr.Zero;
        }

        if (msg == NativeMethods.WM_TRAYICON)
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
        }
        else if (msg == NativeMethods.WM_DESTROY)
        {
            RemoveTrayIcon();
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
            NativeMethods.AppendMenuW(hMenu, NativeMethods.MF_STRING, (UIntPtr)MenuIdToggle, "显示/隐藏日历");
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
            NativeMethods.UnregisterClassW(_windowClassName, _hInstance);
            _hInstance = IntPtr.Zero;
        }
    }
}
