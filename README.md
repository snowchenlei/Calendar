# Snow.Calendar（中华农历）

面向中国用户的万年历核心服务与 Windows 11 桌面日历工具，提供公历、农历、二十四节气、文化节日及国家法定放假日/调休补班日查询与展示。

- 项目主页与调休数据：<https://snowchenlei.github.io/Calendar/>
- 在线演示：<http://calendar.netcore.show/>

## 项目结构

```text
├── src/
│   ├── Snow.Calendar.Common/    # 核心历法、农历、节气与节假日计算类库（.NET 10 + tyme4net）
│   ├── Snow.Calendar.Desktop/   # Windows 桌面端托盘日历浮窗应用（.NET 10 + WinUI 3）
│   ├── Snow.Calendar.Web/       # ASP.NET Core Web 页面与 RESTful API（.NET 10 + Swagger UI）
│   └── Config/                  # 节假日与调休规则配置文件
├── site/                        # GitHub Pages 静态主页源码（部署时同步发布 holiday.json / workday.json）
├── installer/                   # 桌面端打包脚本与 Inno Setup 安装包配置
├── .github/workflows/           # GitHub Actions 自动构建、发布与 Pages 部署工作流
└── GLOSSARY.md                  # 项目领域术语表
```

## 核心功能

### 1. 桌面端（`Snow.Calendar.Desktop`）

- **托盘日历浮窗**：常驻 Windows 系统托盘，点击托盘图标即可呼出轻量无边框月历面板，支持失焦自动收起与多显示器定位。
- **完整历法与调休标记**：展示公历日期、农历日期、二十四节气、文化节日，以及国家法定放假日（「休」）和调休补班日（「班」）。
- **个性化设置**：通过独立设置窗口可配置：
  - 外观主题（跟随系统 / 浅色 / 深色）
  - 每周起始日（周一 / 周日）、非本月补齐日期、周数与周末角标显示
  - 日期副标题显示类别、优先级排序及单个节日开关
  - 悬停显示底部工具栏、失焦自动收起与开机自启

### 2. Web 与接口服务（`Snow.Calendar.Web`）

提供简易万年历 Web 演示页面及基于 Swagger UI 的开放接口文档（`/swagger`）：

- **日期与农历查询（`/api/day`）**：按天（`days`）、按月（`months`）查询日历信息及公历转农历（`to_lunar`）。
- **节假日查询（`/api/holiday`）**：按天（`days`）、按月（`months`）、按年（`years`）查询节假日与调休安排。
- **时辰查询（`/api/hour/hours`）**：查询传统时辰信息。
- **页面数据（`/api/home`）**：提供万年历展示所需的聚合数据接口（`content`、`day`）。

## 环境要求

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- **桌面端运行/构建环境**：Windows 10（版本 1809 / 10.0.17763.0 及以上，推荐 Windows 11），支持 `win-x64`、`win-x86`、`win-arm64` 架构。
- **安装包构建（可选）**：[Inno Setup 6](https://jrsoftware.org/isinfo.php)。

## 快速开始

### 运行 Web 端

```powershell
dotnet run --project src/Snow.Calendar.Web/Snow.Calendar.Web.csproj
```

启动后可访问根路径查看万年历页面，或访问 `/swagger` 查看并调试 API 接口。

### 运行桌面端

```powershell
dotnet run --project src/Snow.Calendar.Desktop/Snow.Calendar.Desktop.csproj -p:Platform=x64
```

## 打包与发布

项目提供本地打包脚本 `installer/build-installer.ps1`，用于生成桌面端自包含发布目录与 Inno Setup 安装包（输出至 `artifacts/`）：

```powershell
pwsh ./installer/build-installer.ps1 -Version 1.0.0 -Runtime win-x64 -Configuration Release -SelfContained $true
```

如仅需生成便携版发布文件而跳过安装包制作，可附加 `-SkipInstaller` 参数。

此外，仓库已配置 GitHub Actions 工作流（`.github/workflows/release.yml`），推送 `v*` 标签或手动触发 `workflow_dispatch` 即可自动构建 `win-x64` 安装包与便携压缩包并创建 GitHub Release。

## 节假日规则配置

节假日与调休基准数据位于 `src/Config/` 目录，可随年度官方通知独立更新：

- `holiday.json`：法定放假日配置
- `workday.json`：调休补班日配置
- `solarHoliday.json`：公历文化节日配置
- `lunarHoliday.json`：农历传统节日配置
- `weekHoliday.json`：按“某月第几周星期几”计算的节日配置（如母亲节、父亲节）

## 反馈与建议

如有问题或功能需求，欢迎提交 Issue 讨论。
