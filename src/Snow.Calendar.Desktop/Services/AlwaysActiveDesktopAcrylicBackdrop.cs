using Microsoft.UI.Composition;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Snow.Calendar.Desktop.Interop;

namespace Snow.Calendar.Desktop.Services;

/// <summary>
/// 始终保持激活态渲染的亚克力系统背景，并统一固定 DWM 外边框颜色。
/// 默认 <see cref="DesktopAcrylicBackdrop"/> 会在窗口失焦时退化为不透明纯色（浅色模式下为白底），
/// 且系统启用强调色边框时前/后台窗口外边框颜色也会不同；本类将 IsInputActive 固定为 true，
/// 并按当前主题锁定 DWMWA_BORDER_COLOR，使浮窗与桌面挂件彻底不区分前/后台外观。
/// </summary>
internal sealed class AlwaysActiveDesktopAcrylicBackdrop : SystemBackdrop
{
    // COLORREF (0x00BBGGRR)
    private const int LightUniformBorderColor = 0x00D0D0D0;
    private const int DarkUniformBorderColor = 0x00454545;

    private readonly IntPtr _hwnd;
    private DesktopAcrylicController? _controller;

    public AlwaysActiveDesktopAcrylicBackdrop(IntPtr hwnd)
    {
        _hwnd = hwnd;
    }

    protected override void OnTargetConnected(ICompositionSupportsSystemBackdrop connectedTarget, XamlRoot xamlRoot)
    {
        base.OnTargetConnected(connectedTarget, xamlRoot);

        if (_controller is not null)
        {
            throw new InvalidOperationException("AlwaysActiveDesktopAcrylicBackdrop cannot be attached to multiple targets.");
        }

        if (DesktopAcrylicController.IsSupported())
        {
            _controller = new DesktopAcrylicController();
            _controller.AddSystemBackdropTarget(connectedTarget);
        }

        ApplyConfiguration(connectedTarget, xamlRoot);
    }

    protected override void OnTargetDisconnected(ICompositionSupportsSystemBackdrop disconnectedTarget)
    {
        base.OnTargetDisconnected(disconnectedTarget);

        if (_controller is not null)
        {
            _controller.RemoveSystemBackdropTarget(disconnectedTarget);
            _controller.Dispose();
            _controller = null;
        }
    }

    protected override void OnDefaultSystemBackdropConfigurationChanged(
        ICompositionSupportsSystemBackdrop target,
        XamlRoot xamlRoot)
    {
        base.OnDefaultSystemBackdropConfigurationChanged(target, xamlRoot);
        ApplyConfiguration(target, xamlRoot);
    }

    private void ApplyConfiguration(ICompositionSupportsSystemBackdrop target, XamlRoot xamlRoot)
    {
        SystemBackdropConfiguration defaults = GetDefaultSystemBackdropConfiguration(target, xamlRoot);

        if (_controller is not null)
        {
            SystemBackdropConfiguration config = new()
            {
                IsInputActive = true,
                IsHighContrast = defaults.IsHighContrast,
                HighContrastBackgroundColor = defaults.HighContrastBackgroundColor,
                Theme = defaults.Theme
            };
            _controller.SetSystemBackdropConfiguration(config);
        }

        ApplyUniformBorderColor(defaults, xamlRoot);
    }

    private void ApplyUniformBorderColor(SystemBackdropConfiguration defaults, XamlRoot xamlRoot)
    {
        if (_hwnd == IntPtr.Zero)
        {
            return;
        }

        int borderColor;
        if (defaults.IsHighContrast)
        {
            borderColor = NativeMethods.DWMWA_COLOR_DEFAULT;
        }
        else
        {
            bool isDark = defaults.Theme switch
            {
                SystemBackdropTheme.Dark => true,
                SystemBackdropTheme.Light => false,
                _ => xamlRoot.Content is FrameworkElement root && root.ActualTheme == ElementTheme.Dark
            };
            borderColor = isDark ? DarkUniformBorderColor : LightUniformBorderColor;
        }

        NativeMethods.DwmSetWindowAttribute(
            _hwnd,
            NativeMethods.DWMWA_BORDER_COLOR,
            ref borderColor,
            sizeof(int));
    }
}
