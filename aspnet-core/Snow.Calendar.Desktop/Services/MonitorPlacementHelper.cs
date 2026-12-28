using System.Runtime.InteropServices;
using Snow.Calendar.Desktop.Interop;

namespace Snow.Calendar.Desktop.Services;

/// <summary>
/// 统一解析目标显示器工作区与对应 DPI 缩放比例，避免跨 DPI 多屏定位偏差。
/// </summary>
internal static class MonitorPlacementHelper
{
    public static bool TryGetMonitorMetrics(
        IntPtr hwnd,
        bool preferCursorMonitor,
        out NativeMethods.RECT workArea,
        out double scale)
    {
        IntPtr hMonitor = ResolveMonitor(hwnd, preferCursorMonitor);

        var monitorInfo = new NativeMethods.MONITORINFO
        {
            cbSize = (uint)Marshal.SizeOf<NativeMethods.MONITORINFO>()
        };

        if (hMonitor == IntPtr.Zero || !NativeMethods.GetMonitorInfoW(hMonitor, ref monitorInfo))
        {
            workArea = default;
            scale = 1.0;
            return false;
        }

        workArea = monitorInfo.rcWork;
        scale = GetScaleForMonitor(hMonitor, hwnd);
        return true;
    }

    private static IntPtr ResolveMonitor(IntPtr hwnd, bool preferCursorMonitor)
    {
        IntPtr hMonitor = IntPtr.Zero;
        if (preferCursorMonitor && NativeMethods.GetCursorPos(out NativeMethods.POINT cursorPt))
        {
            hMonitor = NativeMethods.MonitorFromPoint(cursorPt, NativeMethods.MONITOR_DEFAULTTONEAREST);
        }

        if (hMonitor == IntPtr.Zero)
        {
            hMonitor = NativeMethods.MonitorFromWindow(hwnd, NativeMethods.MONITOR_DEFAULTTONEAREST);
        }

        if (hMonitor == IntPtr.Zero)
        {
            IntPtr taskbarHwnd = NativeMethods.FindWindowW("Shell_TrayWnd", null);
            hMonitor = NativeMethods.MonitorFromWindow(
                taskbarHwnd != IntPtr.Zero ? taskbarHwnd : hwnd,
                NativeMethods.MONITOR_DEFAULTTONEAREST);
        }

        return hMonitor;
    }

    private static double GetScaleForMonitor(IntPtr hMonitor, IntPtr fallbackHwnd)
    {
        if (NativeMethods.GetDpiForMonitor(
                hMonitor,
                NativeMethods.MDT_EFFECTIVE_DPI,
                out uint dpiX,
                out _) == 0
            && dpiX > 0)
        {
            return dpiX / 96.0;
        }

        uint windowDpi = NativeMethods.GetDpiForWindow(fallbackHwnd);
        return (windowDpi == 0 ? 96u : windowDpi) / 96.0;
    }
}
