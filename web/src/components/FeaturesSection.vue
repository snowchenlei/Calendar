<template>
  <section id="features" class="section">
    <div class="container">
      <div class="section-header">
        <div class="section-eyebrow">Features</div>
        <h2 class="section-title">为日常看历与查调休而打磨</h2>
        <p class="section-subtitle">
          克制的纯工具边界，不捆绑多余功能、不注入任务栏进程，贴合 Windows 11 原生体验。
        </p>
      </div>

      <div class="features-grid">
        <article class="feature-card">
          <div class="feature-icon" aria-hidden="true">
            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
              <rect x="3" y="4" width="18" height="16" rx="3" />
              <path d="M8 2v4M16 2v4M3 10h18" />
            </svg>
          </div>
          <h3>托盘日历浮窗</h3>
          <p>常驻系统托盘，点击图标或使用全局快捷键即刻呼出，失焦自动收起，支持多显示器精准定位。</p>
        </article>

        <article class="feature-card">
          <div class="feature-icon" aria-hidden="true">
            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
              <rect x="2" y="3" width="20" height="14" rx="2" />
              <path d="M8 21h8M12 17v4" />
            </svg>
          </div>
          <h3>桌面日历挂件</h3>
          <p>支持启用轻量桌面挂件贴附桌面，自由调整位置与外观参数，随时扫视当月排班与假期。</p>
        </article>

        <article class="feature-card">
          <div class="feature-icon" aria-hidden="true">
            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
              <circle cx="12" cy="12" r="9" />
              <path d="M12 3a6 6 0 0 0 0 18 6 6 0 0 0 0-18z" />
            </svg>
          </div>
          <h3>完整农历与节气</h3>
          <p>内嵌纯托管历法引擎，离线计算公历、农历、干支纪年、二十四节气、纳音五行与二十八宿。</p>
        </article>

        <article class="feature-card">
          <div class="feature-icon" aria-hidden="true">
            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
              <path d="M21 12a9 9 0 0 0-9-9 9.75 9.75 0 0 0-6.74 2.74L3 8" />
              <path d="M3 3v5h5" />
              <path d="M3 12a9 9 0 0 0 9 9 9.75 9.75 0 0 0 6.74-2.74L21 16" />
              <path d="M16 16h5v5" />
            </svg>
          </div>
          <h3>年度调休热同步</h3>
          <p>通过 GitHub Pages 静态分发 <code>holiday.json</code> 与 <code>workday.json</code>，支持 ETag 增量检测、原子缓存与即时热刷新。</p>
        </article>

        <article class="feature-card">
          <div class="feature-icon" aria-hidden="true">
            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
              <path d="M12 20h9" />
              <path d="M16.5 3.5a2.121 2.121 0 1 1 3 3L7 19l-4 1 1-4Z" />
            </svg>
          </div>
          <h3>自定义节日与排序</h3>
          <p>独立设置窗口可定制每周起始日、副标题优先级、单个节日开关，以及公历/农历/按周自定义纪念日。</p>
        </article>

        <article class="feature-card">
          <div class="feature-icon" aria-hidden="true">
            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
              <path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z" />
              <path d="m9 12 2 2 4-4" />
            </svg>
          </div>
          <h3>Fluent 外观与安全升级</h3>
          <p>采用 WinUI 3 亚克力材质并支持深浅色跟随系统，内置 GitHub Release 检查更新与 SHA256 校验。</p>
        </article>
      </div>
    </div>
  </section>
</template>

<style scoped>
.features-grid {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 18px;
}

.feature-card {
  background: var(--bg-card);
  border: 1px solid var(--border);
  border-radius: var(--radius-md);
  padding: 22px;
  box-shadow: var(--shadow-sm);
}

.feature-icon {
  width: 40px;
  height: 40px;
  border-radius: 10px;
  background: var(--accent-soft);
  color: var(--accent);
  display: inline-flex;
  align-items: center;
  justify-content: center;
  margin-bottom: 14px;
}

.feature-icon svg {
  width: 20px;
  height: 20px;
}

.feature-card h3 {
  margin: 0 0 8px;
  font-size: 16px;
  line-height: 1.35;
}

.feature-card p {
  margin: 0;
  font-size: 14px;
  color: var(--text-secondary);
}

@media (max-width: 900px) {
  .features-grid {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }
}

@media (max-width: 600px) {
  .features-grid {
    grid-template-columns: 1fr;
  }
}
</style>
