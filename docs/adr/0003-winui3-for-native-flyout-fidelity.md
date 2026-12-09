# 0003. 桌面端采用 WinUI 3 实现原生 Win11 浮窗质感

我们决定使用 WinUI 3（Windows App SDK）构建 `Snow.Calendar.Desktop`，以获得与 Windows 11 原生任务栏浮窗同源的 Fluent 2 控件、亚克力/云母材质及原生动效，并通过 Win32 托盘桥接补齐系统托盘能力。

## Considered Options

- **.NET 10 WPF + Fluent 主题**：托盘图标生态更成熟、运行开销更低，但控件动效与原生亚克力/阴影细节还原度不如 WinUI 3 与系统外壳同源。
- **Avalonia UI / WebView2**：跨平台或前端复用能力强，但与 Windows 11 原生 Shell 浮窗视觉融合度较弱。
