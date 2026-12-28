<script setup lang="ts">
import { computed, onMounted, ref } from "vue";
import AlmanacCalendar from "./components/AlmanacCalendar.vue";
import DownloadSection from "./components/DownloadSection.vue";
import FeaturesSection from "./components/FeaturesSection.vue";
import OpenDataSection from "./components/OpenDataSection.vue";
import SiteFooter from "./components/SiteFooter.vue";
import SiteHeader from "./components/SiteHeader.vue";
import { createEmptyConfigs, loadCalendarConfigs } from "./services/configLoader";
import { FALLBACK_RELEASE_URL, loadLatestRelease, REPO_URL } from "./services/releaseLoader";
import type { CalendarConfigs, LatestReleaseInfo } from "./types/calendar";

const THEME_STORAGE_KEY = "snow-calendar-theme";

const theme = ref<"light" | "dark">("light");
const configs = ref<CalendarConfigs>(createEmptyConfigs());
const release = ref<LatestReleaseInfo | null>(null);

const heroPillText = computed(() =>
  release.value?.tagName
    ? `Windows 11 原生 WinUI 3 · 最新版本 ${release.value.tagName}`
    : "Windows 11 原生 WinUI 3 · 开源免费"
);

const heroDownloadHref = computed(
  () => release.value?.installer?.url || release.value?.htmlUrl || FALLBACK_RELEASE_URL
);

const heroDownloadLabel = computed(() =>
  release.value?.installer && release.value?.tagName
    ? `下载 ${release.value.tagName} 安装版`
    : "下载最新版本"
);

const coverageMetaText = computed(() =>
  configs.value.minYear && configs.value.maxYear
    ? `覆盖 ${configs.value.minYear}–${configs.value.maxYear} 年法定调休`
    : "覆盖多年法定调休"
);

function applyTheme(next: "light" | "dark") {
  theme.value = next;
  document.documentElement.dataset.theme = next;
}

function toggleTheme() {
  const next = theme.value === "dark" ? "light" : "dark";
  localStorage.setItem(THEME_STORAGE_KEY, next);
  applyTheme(next);
}

onMounted(() => {
  const saved = localStorage.getItem(THEME_STORAGE_KEY);
  const preferredDark =
    window.matchMedia && window.matchMedia("(prefers-color-scheme: dark)").matches;
  applyTheme(saved === "dark" || saved === "light" ? saved : preferredDark ? "dark" : "light");

  loadCalendarConfigs().then((data) => {
    configs.value = data;
  });

  loadLatestRelease().then((info) => {
    release.value = info;
  });
});
</script>

<template>
  <SiteHeader :theme="theme" @toggle-theme="toggleTheme" />

  <main>
    <section id="calendar" class="hero">
      <div class="container">
        <div class="hero-intro">
          <div>
            <div class="pill">
              <span class="pill-dot" />
              <span>{{ heroPillText }}</span>
            </div>
            <h1>中华农历 · 万年历与 Windows 桌面调休工具</h1>
            <p class="hero-desc">
              在线查询 1901–2100 年公历、农历、干支、纳音五行、二十四节气、文化节日与法定「休 / 班」调休安排；也可下载 Windows 11 托盘浮窗与桌面挂件离线使用。
            </p>
          </div>

          <div class="hero-actions-col">
            <div class="hero-actions">
              <a
                class="btn btn-primary"
                :href="heroDownloadHref"
                target="_blank"
                rel="noopener noreferrer"
              >
                {{ heroDownloadLabel }}
              </a>
              <a
                class="btn btn-secondary"
                :href="REPO_URL"
                target="_blank"
                rel="noopener noreferrer"
              >
                查看源码
              </a>
            </div>
            <div class="hero-meta">
              <span>Windows 10 / 11</span>
              <span>·</span>
              <span>离线优先</span>
              <span>·</span>
              <span>{{ coverageMetaText }}</span>
            </div>
          </div>
        </div>

        <AlmanacCalendar :configs="configs" />
      </div>
    </section>

    <FeaturesSection />
    <OpenDataSection :configs="configs" />
    <DownloadSection :release="release" />
  </main>

  <SiteFooter />
</template>

<style scoped>
.hero {
  padding: 40px 0 48px;
}

.hero-intro {
  display: flex;
  align-items: flex-end;
  justify-content: space-between;
  flex-wrap: wrap;
  gap: 20px 32px;
  margin-bottom: 28px;
}

.pill {
  display: inline-flex;
  align-items: center;
  gap: 8px;
  padding: 5px 12px;
  border-radius: 999px;
  font-size: 12.5px;
  font-weight: 600;
  color: var(--accent);
  background: var(--accent-soft);
  margin-bottom: 12px;
}

.pill-dot {
  width: 7px;
  height: 7px;
  border-radius: 50%;
  background: var(--accent);
}

.hero h1 {
  margin: 0 0 10px;
  font-size: clamp(26px, 3.4vw, 38px);
  line-height: 1.2;
  letter-spacing: -0.025em;
}

.hero-desc {
  margin: 0;
  font-size: 15px;
  color: var(--text-secondary);
  max-width: 680px;
}

.hero-actions-col {
  display: flex;
  flex-direction: column;
  align-items: flex-end;
  gap: 10px;
}

.hero-actions {
  display: flex;
  flex-wrap: wrap;
  gap: 10px;
}

.hero-meta {
  display: flex;
  flex-wrap: wrap;
  gap: 6px 12px;
  font-size: 12.5px;
  color: var(--text-muted);
}

@media (max-width: 860px) {
  .hero-actions-col {
    align-items: flex-start;
  }
}
</style>
