using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Snow.Calendar.Desktop.Interop;
using Snow.Calendar.Desktop.Models;
using Snow.Calendar.Desktop.Services;
using Windows.Graphics;
using Windows.System;
using WinRT.Interop;

namespace Snow.Calendar.Desktop;

public sealed partial class MainWindow : Window
{
    private const double FlyoutWidthDip = 360;
    private const double FlyoutHeightDip = 406;
    private const double WorkAreaMarginDip = 12;

    private readonly CalendarGridService _gridService;
    private readonly IntPtr _hwnd;
    private DateTime _lastLoadedDate = DateTime.MinValue;
    private DateTime _lastDeactivatedUtc = DateTime.MinValue;
    private bool _isExiting;

    public MainWindow(CalendarGridService gridService)
    {
        _gridService = gridService;
        InitializeComponent();

        _hwnd = WindowNative.GetWindowHandle(this);
        ConfigureFlyoutWindow();
        RefreshCurrentMonth();

        Activated += OnWindowActivated;
    }

    public void ToggleFlyout()
    {
        if (AppWindow.IsVisible)
        {
            HideFlyout();
            return;
        }

        // 点击托盘图标时，系统会先触发一次失焦隐藏，紧接着才派发 WM_LBUTTONUP；
        // 若距上次失焦不足 250ms，视为点击托盘关闭，避免重新弹出。
        if ((DateTime.UtcNow - _lastDeactivatedUtc).TotalMilliseconds < 250)
        {
            return;
        }

        ShowFlyout();
    }

    public void ShowFlyout()
    {
        DateTime today = DateTime.Today;
        if (_lastLoadedDate != today)
        {
            RefreshCurrentMonth();
        }

        PositionAtWorkAreaBottomRight();
        AppWindow.Show(true);
        NativeMethods.SetForegroundWindow(_hwnd);
        RootGrid.Focus(FocusState.Programmatic);
    }

    public void HideFlyout()
    {
        if (AppWindow.IsVisible)
        {
            AppWindow.Hide();
        }
    }

    public void ForceClose()
    {
        _isExiting = true;
        Close();
    }

    private void ConfigureFlyoutWindow()
    {
        SystemBackdrop = new DesktopAcrylicBackdrop();
        ExtendsContentIntoTitleBar = true;

        AppWindow.IsShownInSwitchers = false;
        AppWindow.Closing += (_, args) =>
        {
            if (!_isExiting)
            {
                args.Cancel = true;
                HideFlyout();
            }
        };

        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
            presenter.SetBorderAndTitleBar(true, false);
        }

        int cornerPreference = NativeMethods.DWMWCP_ROUND;
        NativeMethods.DwmSetWindowAttribute(
            _hwnd,
            NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE,
            ref cornerPreference,
            sizeof(int));

        AppWindow.Hide();
    }

    private void RefreshCurrentMonth()
    {
        DateTime today = DateTime.Today;
        _lastLoadedDate = today;

        MonthTitleText.Text = $"{today.Year}年{today.Month}月";
        TodaySummaryText.Text = $"{today.Month}月{today.Day}日 {FormatWeekDay(today.DayOfWeek)}";

        IReadOnlyList<CalendarDayCell> cells = _gridService.BuildMonthGrid(today.Year, today.Month, today);
        CalendarGridRepeater.ItemsSource = cells;
    }

    private void PositionAtWorkAreaBottomRight()
    {
        IntPtr hMonitor = IntPtr.Zero;
        if (NativeMethods.GetCursorPos(out NativeMethods.POINT cursorPt))
        {
            hMonitor = NativeMethods.MonitorFromPoint(cursorPt, NativeMethods.MONITOR_DEFAULTTONEAREST);
        }

        if (hMonitor == IntPtr.Zero)
        {
            IntPtr taskbarHwnd = NativeMethods.FindWindowW("Shell_TrayWnd", null);
            hMonitor = NativeMethods.MonitorFromWindow(
                taskbarHwnd != IntPtr.Zero ? taskbarHwnd : _hwnd,
                NativeMethods.MONITOR_DEFAULTTONEAREST);
        }

        var monitorInfo = new NativeMethods.MONITORINFO
        {
            cbSize = (uint)Marshal.SizeOf<NativeMethods.MONITORINFO>()
        };

        if (!NativeMethods.GetMonitorInfoW(hMonitor, ref monitorInfo))
        {
            return;
        }

        uint dpi = NativeMethods.GetDpiForWindow(_hwnd);
        double scale = (dpi == 0 ? 96u : dpi) / 96.0;

        int widthPx = (int)Math.Round(FlyoutWidthDip * scale);
        int heightPx = (int)Math.Round(FlyoutHeightDip * scale);
        int marginPx = (int)Math.Round(WorkAreaMarginDip * scale);

        int x = monitorInfo.rcWork.Right - widthPx - marginPx;
        int y = monitorInfo.rcWork.Bottom - heightPx - marginPx;

        AppWindow.MoveAndResize(new RectInt32(x, y, widthPx, heightPx));
    }

    private void OnWindowActivated(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState == WindowActivationState.Deactivated)
        {
            _lastDeactivatedUtc = DateTime.UtcNow;
            HideFlyout();
        }
    }

    private void OnRootGridKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            HideFlyout();
        }
    }

    private static string FormatWeekDay(DayOfWeek dayOfWeek) => dayOfWeek switch
    {
        DayOfWeek.Monday => "星期一",
        DayOfWeek.Tuesday => "星期二",
        DayOfWeek.Wednesday => "星期三",
        DayOfWeek.Thursday => "星期四",
        DayOfWeek.Friday => "星期五",
        DayOfWeek.Saturday => "星期六",
        DayOfWeek.Sunday => "星期日",
        _ => string.Empty
    };
}
