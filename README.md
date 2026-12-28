# Snow.Calendar（中华农历）

面向中国用户的万年历与 Windows 11 桌面日历工具，提供公历、农历、干支、纳音五行、二十四节气、文化节日及国家法定放假日/调休补班日查询与展示。

- 在线万年历、项目主页与调休数据：<https://snowchenlei.github.io/Calendar/>

## 项目结构

```text
├── aspnet-core/
│   ├── Snow.Calendar.Common/    # 核心历法、农历、节气与节假日计算类库（.NET 10 + tyme4net）
│   ├── Snow.Calendar.Desktop/   # Windows 桌面端托盘日历浮窗应用（.NET 10 + WinUI 3）
│   ├── Config/                  # 节假日与调休规则共享配置文件
│   └── Snow.Calendar.sln        # .NET 解决方案文件
├── web/                         # 纯前端万年历与官网（Vue 3 + Vite + TypeScript + tyme4ts，构建后部署至 GitHub Pages）
├── installer/                   # 桌面端打包脚本与 Inno Setup 安装包配置
├── .github/workflows/           # GitHub Actions 自动构建、发布与 Pages 部署工作流
└── GLOSSARY.md                  # 项目领域术语表
```

## 核心功能

### 1. 桌面端（`aspnet-core/Snow.Calendar.Desktop`）

- **托盘日历浮窗**：常驻 Windows 系统托盘，点击托盘图标即可呼出轻量无边框月历面板，支持失焦自动收起与多显示器定位。
- **完整历法与调休标记**：展示公历日期、农历日期、二十四节气、文化节日，以及国家法定放假日（「休」）和调休补班日（「班」）。
- **个性化设置**：通过独立设置窗口可配置：
  - 外观主题（跟随系统 / 浅色 / 深色）
  - 每周起始日（周一 / 周日）、非本月补齐日期、周数与周末角标显示
  - 日期副标题显示类别、优先级排序及单个节日开关
  - 悬停显示底部工具栏、失焦自动收起与开机自启

### 2. Web 纯前端万年历与主页（`web/`）

基于 **Vue 3 + Vite + TypeScript + `tyme4ts`** 构建，可直接打包为纯静态资源托管于 GitHub Pages：

- **交互式万年历**：支持 1901–2100 年月切换、主要节日快捷跳转、周一/周日起始切换与浅色/深色主题。
- **完整单日历法详情**：展示公历、农历、干支、生肖、年/月/日纳音五行、二十四节气进度、星座、星宫、守护行星、二十八宿、文化节日与法定调休状态。
- **调休数据托管与年度速览**：构建时自动同步 `aspnet-core/Config/*.json` 至 `dist/config/`，提供年度放假/补班统计及桌面端热更新静态 JSON 地址。

## 环境要求

- **桌面端**：[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)，Windows 10（版本 1809 / 10.0.17763.0 及以上，推荐 Windows 11），支持 `win-x64`、`win-x86`、`win-arm64` 架构。
- **Web 前端**：Node.js 20+（推荐 22 LTS）。
- **安装包构建（可选）**：[Inno Setup 6](https://jrsoftware.org/isinfo.php)。

## 快速开始

### 运行 Web 端

```powershell
cd web
npm install
npm run dev
```

打包纯静态产物（输出至 `web/dist/`，含 `config/*.json`）：

```powershell
cd web
npm run build
```

### 运行桌面端

```powershell
dotnet run --project aspnet-core/Snow.Calendar.Desktop/Snow.Calendar.Desktop.csproj -p:Platform=x64
```

## 打包与发布

项目提供本地打包脚本 `installer/build-installer.ps1`，用于生成桌面端自包含发布目录与 Inno Setup 安装包（输出至 `artifacts/`）：

```powershell
pwsh ./installer/build-installer.ps1 -Version 1.0.0 -Runtime win-x64 -Configuration Release -SelfContained $true
```

如仅需生成便携版发布文件而跳过安装包制作，可附加 `-SkipInstaller` 参数。

此外，仓库已配置 GitHub Actions 工作流：
- `.github/workflows/pages.yml`：校验年度调休配置、构建 `web/` 静态产物并自动部署至 GitHub Pages。
- `.github/workflows/release.yml`：推送 `v*` 标签或手动触发 `workflow_dispatch` 自动构建 `win-x64` 安装包与便携压缩包并创建 GitHub Release。

## 节假日规则配置

节假日与调休基准数据位于 `aspnet-core/Config/` 目录，可随年度官方通知独立更新：

- `holiday.json`：法定放假日配置
- `workday.json`：调休补班日配置
- `solarHoliday.json`：公历文化节日配置
- `lunarHoliday.json`：农历传统节日配置
- `weekHoliday.json`：按“某月第几周星期几”计算的节日配置（如母亲节、父亲节）

## 反馈与建议

如有问题或功能需求，欢迎提交 Issue 讨论。
