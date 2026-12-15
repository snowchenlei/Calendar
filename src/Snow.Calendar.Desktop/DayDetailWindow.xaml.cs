using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Snow.Calendar.Common.Model;
using Snow.Calendar.Desktop.Interop;
using Snow.Calendar.Desktop.Models;
using Windows.Graphics;
using WinRT.Interop;

namespace Snow.Calendar.Desktop;

/// <summary>
/// 紧贴托盘日历浮窗左侧显示的独立单日详情附属浮窗，避免主月历窗口缩放重排闪烁。
/// </summary>
public sealed partial class DayDetailWindow : Window
{
    public const double DetailWindowWidthDip = 256;
    public const double VisualGapDip = 2;

    private readonly IntPtr _hwnd;
    private bool _isExiting;

    public IntPtr Hwnd => _hwnd;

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

    public void UpdateDetail(CalendarDayDetail detail)
    {
        DetailSolarDateText.Text = detail.SolarDateTitle;
        DetailWeekdayText.Text = detail.WeekdayText;
        DetailRelativeDayText.Text = detail.RelativeDayText;

        DetailHolidayBadge.Visibility = detail.EffectiveDayType == DayType.Holiday
            ? Visibility.Visible
            : Visibility.Collapsed;
        DetailWorkBadge.Visibility = detail.EffectiveDayType == DayType.CompensationWork
            ? Visibility.Visible
            : Visibility.Collapsed;
        DetailWeekendBadge.Visibility = detail.EffectiveDayType == DayType.Weekend
            ? Visibility.Visible
            : Visibility.Collapsed;
        DetailWorkdayBadge.Visibility = detail.EffectiveDayType == DayType.Workday
            ? Visibility.Visible
            : Visibility.Collapsed;

        DetailLunarDateText.Text = detail.LunarDateText;
        DetailSexagenaryText.Text = detail.SexagenaryText;

        if (detail.HasHolidays)
        {
            DetailHolidaysText.Text = string.Join(" · ", detail.Holidays);
            DetailHolidaysCard.Visibility = Visibility.Visible;
        }
        else
        {
            DetailHolidaysText.Text = string.Empty;
            DetailHolidaysCard.Visibility = Visibility.Collapsed;
        }

        DetailSolarTermText.Text = detail.SolarTermSummary;
        DetailYearProgressText.Text = detail.YearProgressText;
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
    }

    public void ForceClose()
    {
        _isExiting = true;
        Activated -= OnWindowActivated;
        Close();
    }

    private void ConfigureWindow(IntPtr ownerHwnd)
    {
        SystemBackdrop = new DesktopAcrylicBackdrop();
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

        if (ownerHwnd != IntPtr.Zero)
        {
            NativeMethods.SetWindowLongPtr(_hwnd, NativeMethods.GWLP_HWNDPARENT, ownerHwnd);
        }

        AppWindow.Hide();
    }

    private void OnDetailCloseButtonClick(object sender, RoutedEventArgs e)
    {
        CloseRequested?.Invoke();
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
