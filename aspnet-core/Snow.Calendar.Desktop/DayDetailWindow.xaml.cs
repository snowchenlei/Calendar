using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Snow.Calendar.Common.Model;
using Snow.Calendar.Desktop.Interop;
using Snow.Calendar.Desktop.Models;
using Snow.Calendar.Desktop.Services;
using Windows.Graphics;
using WinRT.Interop;

namespace Snow.Calendar.Desktop;

/// <summary>
/// 紧贴托盘日历浮窗左侧显示的独立单日详情附属浮窗，避免主月历窗口缩放重排闪烁。
/// </summary>
public sealed partial class DayDetailWindow : Window
{
    public const double DetailWindowWidthDip = 300;
    public const double VisualGapDip = 2;

    private readonly IntPtr _hwnd;
    private bool _isExiting;

    public IntPtr Hwnd => _hwnd;

    public bool IsVisible => AppWindow.IsVisible;

    public event Action? CloseRequested;

    public event Action? Deactivated;

    public DayDetailWindow(IntPtr ownerHwnd)
    {
        InitializeComponent();
        _hwnd = WindowNative.GetWindowHandle(this);
        ConfigureWindow(ownerHwnd);
        Activated += OnWindowActivated;
    }

    public void ApplyTheme(ElementTheme theme)
    {
        RootGrid.RequestedTheme = theme;
    }

    public void SetAlpha(byte alpha)
    {
        NativeMethods.SetLayeredWindowAttributes(_hwnd, 0, alpha, NativeMethods.LWA_ALPHA);
    }

    public void SetCloaked(bool cloaked)
    {
        int value = cloaked ? 1 : 0;
        NativeMethods.DwmSetWindowAttribute(_hwnd, NativeMethods.DWMWA_CLOAK, ref value, sizeof(int));
    }

    public void UpdateDetail(CalendarDayDetail detail)
    {
        DetailSolarDateText.Text = detail.SolarDateTitle;
        DetailRelativeDayText.Text = detail.RelativeDayText;

        bool showHolidayBadge = detail.EffectiveDayType == DayType.Holiday;
        bool showWorkBadge = detail.EffectiveDayType == DayType.CompensationWork;
        bool showWeekendBadge = detail.EffectiveDayType == DayType.Weekend;

        DetailHolidayBadge.Visibility = showHolidayBadge ? Visibility.Visible : Visibility.Collapsed;
        DetailWorkBadge.Visibility = showWorkBadge ? Visibility.Visible : Visibility.Collapsed;
        DetailWeekendBadge.Visibility = showWeekendBadge ? Visibility.Visible : Visibility.Collapsed;
        DetailTypeHeaderPanel.Visibility = showHolidayBadge || showWorkBadge || showWeekendBadge
            ? Visibility.Visible
            : Visibility.Collapsed;

        DetailYearProgressText.Text = detail.YearProgressText;
        DetailLunarSummaryText.Text = detail.LunarSummaryText;
        DetailRecommendsText.Text = detail.RecommendsText;
        DetailAvoidsText.Text = detail.AvoidsText;

        if (detail.HasHolidays)
        {
            DetailHolidaysText.Text = string.Join(" · ", detail.Holidays);
            DetailHolidaysText.Visibility = Visibility.Visible;
        }
        else
        {
            DetailHolidaysText.Text = string.Empty;
            DetailHolidaysText.Visibility = Visibility.Collapsed;
        }

        if (detail.HasNextHoliday)
        {
            DetailNextHolidayText.Text = detail.NextHolidaySummary;
            DetailNextHolidayText.Visibility = Visibility.Visible;
        }
        else
        {
            DetailNextHolidayText.Text = string.Empty;
            DetailNextHolidayText.Visibility = Visibility.Collapsed;
        }

        DetailHolidaysCard.Visibility = detail.HasHolidays || detail.HasNextHoliday
            ? Visibility.Visible
            : Visibility.Collapsed;

        DetailSolarTermText.Text = detail.SolarTermSummary;
    }

    public void ShowNextTo(RectInt32 mainRectPx, int mainVisibleLeftPx, int frameInsetXPx, int workAreaLeftPx, double scale)
    {
        PositionNextTo(mainRectPx, mainVisibleLeftPx, frameInsetXPx, workAreaLeftPx, scale);
        if (!AppWindow.IsVisible)
        {
            AppWindow.Show(false);
        }
    }

    public void PositionNextTo(RectInt32 mainRectPx, int mainVisibleLeftPx, int frameInsetXPx, int workAreaLeftPx, double scale)
    {
        int widthPx = (int)Math.Round(DetailWindowWidthDip * scale);
        int visualGapPx = (int)Math.Round(VisualGapDip * scale);
        int minLeftPx = workAreaLeftPx + (int)Math.Round(12 * scale) - frameInsetXPx;

        // 对齐两窗的可见边框：详情窗可见右边缘 = 主窗可见左边缘 - visualGapPx
        int x = Math.Max(minLeftPx, mainVisibleLeftPx - visualGapPx + frameInsetXPx - widthPx);
        int y = mainRectPx.Y;
        int heightPx = mainRectPx.Height;

        AppWindow.MoveAndResize(new RectInt32(x, y, widthPx, heightPx));
    }

    public void HideDetail()
    {
        if (AppWindow.IsVisible)
        {
            AppWindow.Hide();
        }

        SetCloaked(false);
    }

    public void ForceClose()
    {
        _isExiting = true;
        Activated -= OnWindowActivated;
        Close();
    }

    private void ConfigureWindow(IntPtr ownerHwnd)
    {
        SystemBackdrop = new AlwaysActiveDesktopAcrylicBackdrop(_hwnd);
        ExtendsContentIntoTitleBar = true;

        AppWindow.IsShownInSwitchers = false;
        AppWindow.Closing += (_, args) =>
        {
            if (!_isExiting)
            {
                args.Cancel = true;
                CloseRequested?.Invoke();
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

        int disableTransitions = 1;
        NativeMethods.DwmSetWindowAttribute(
            _hwnd,
            NativeMethods.DWMWA_TRANSITIONS_FORCEDISABLED,
            ref disableTransitions,
            sizeof(int));

        nint exStyle = NativeMethods.GetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE);
        NativeMethods.SetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE, exStyle | NativeMethods.WS_EX_LAYERED);
        SetAlpha(255);

        if (ownerHwnd != IntPtr.Zero)
        {
            NativeMethods.SetWindowLongPtr(_hwnd, NativeMethods.GWLP_HWNDPARENT, ownerHwnd);
        }

        AppWindow.Hide();
    }

    private void OnRootGridKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Escape)
        {
            e.Handled = true;
            CloseRequested?.Invoke();
        }
    }

    private void OnWindowActivated(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState == WindowActivationState.Deactivated)
        {
            Deactivated?.Invoke();
        }
    }
}
