# 0002. 采用共享节假日配置与桌面端离线优先策略

桌面端直接引用 `Snow.Calendar.Common` 在本地完成万年历与节假日计算，并与 Web 项目共享同一套 `src/Config/*.json` 基准节假日规则配置，不依赖实时调用 `Snow.Calendar.Web` HTTP 接口。

运行时策略为“离线优先 + 可选远程同步”：

- 文化节日配置（`solarHoliday.json`、`lunarHoliday.json`、`weekHoliday.json`）保持本地随包副本 + 程序集内嵌资源只读加载。
- 年度调休配置（`holiday.json`、`workday.json`）由 GitHub Actions 校验后发布至 GitHub Pages（`https://snowchenlei.github.io/Calendar/config/`），使客户端同步地址与 Git 分支名和仓库目录结构解耦；桌面端整文件批次拉取校验并原子缓存至 `%LocalAppData%\Snow.Calendar\Config\`（配合 `sync-meta.json` 记录 ETag、SHA256 与应用版本）。
- 年度调休加载优先级为：远程缓存目录 > 程序目录 `Config` > 程序集内嵌资源；当随包配置最大年份更高，或最大年份相同且应用版本已升级时，优先使用随包配置以避免离线升级回退。
- 远程同步采用与 `UpdateService` 一致的直连 HTTPS、15 秒超时和启动后延迟 3 秒静默检查策略，并提供独立开关与手动触发入口；任一文件拉取或校验失败均保留现有配置不变，成功后在进程内原子替换并即时刷新浮窗、详情窗与桌面挂件。

## Considered Options

- **桌面端强依赖 `Snow.Calendar.Web` API**：可统一服务端下发，但会导致断网不可用、存在启动网络延迟且强制用户额外部署服务端。
- **桌面端静态复制一份配置且不支持运行时更新**：实现最简单，但每年国务院公布新调休安排后都必须重新编译并分发客户端安装包。
- **改用 SQLite 存储节假日数据**：对合计仅约 5 KB 的年度配置属于过度设计，引入原生依赖并丧失直接拉取 GitHub JSON 与审阅 diff 的便利。
