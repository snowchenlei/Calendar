<script setup lang="ts">
import { computed } from "vue";
import { FALLBACK_RELEASE_URL } from "../services/releaseLoader";
import type { LatestReleaseInfo } from "../types/calendar";

const props = defineProps<{
  release: LatestReleaseInfo | null;
}>();

const installerHref = computed(
  () => props.release?.installer?.url || props.release?.htmlUrl || FALLBACK_RELEASE_URL
);
const portableHref = computed(
  () => props.release?.portable?.url || props.release?.htmlUrl || FALLBACK_RELEASE_URL
);
const installerNote = computed(() => {
  const asset = props.release?.installer;
  if (!asset) return "前往 GitHub Releases 获取";
  return asset.sizeText ? `${asset.name} · ${asset.sizeText}` : asset.name;
});
const portableNote = computed(() => {
  const asset = props.release?.portable;
  if (!asset) return "前往 GitHub Releases 获取";
  return asset.sizeText ? `${asset.name} · ${asset.sizeText}` : asset.name;
});
</script>

<template>
  <section id="download" class="section">
    <div class="container">
      <div class="section-header">
        <div class="section-eyebrow">Download</div>
        <h2 class="section-title">下载 Snow.Calendar 桌面端</h2>
        <p class="section-subtitle">
          支持 Windows 10（1809 及以上）与 Windows 11，默认提供自包含 <code>win-x64</code> 发行包，无需额外安装 .NET 运行时。
        </p>
      </div>

      <div class="download-grid">
        <article class="download-card">
          <div>
            <h3>安装版（推荐）</h3>
            <p>使用 Inno Setup 标准安装向导，支持一键配置开机自启，并可在设置窗口内直接静默下载并升级到新版本。</p>
          </div>
          <div class="download-card-footer">
            <a
              class="btn btn-primary"
              :href="installerHref"
              target="_blank"
              rel="noopener noreferrer"
            >
              下载安装版
            </a>
            <span class="download-note">{{ installerNote }}</span>
          </div>
        </article>

        <article class="download-card">
          <div>
            <h3>便携版（免安装）</h3>
            <p>解压即可运行，不写入系统卸载项，适合绿色软件使用习惯或在多台电脑间随身携带。</p>
          </div>
          <div class="download-card-footer">
            <a
              class="btn btn-secondary"
              :href="portableHref"
              target="_blank"
              rel="noopener noreferrer"
            >
              下载便携版
            </a>
            <span class="download-note">{{ portableNote }}</span>
          </div>
        </article>
      </div>
    </div>
  </section>
</template>

<style scoped>
.download-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 18px;
}

.download-card {
  display: flex;
  flex-direction: column;
  justify-content: space-between;
  gap: 16px;
  background: var(--bg-card);
  border: 1px solid var(--border);
  border-radius: var(--radius-md);
  padding: 24px;
  box-shadow: var(--shadow-sm);
}

.download-card h3 {
  margin: 0 0 6px;
  font-size: 18px;
}

.download-card p {
  margin: 0;
  font-size: 14px;
  color: var(--text-secondary);
}

.download-card-footer {
  display: flex;
  align-items: center;
  justify-content: space-between;
  flex-wrap: wrap;
  gap: 10px;
}

.download-note {
  font-size: 12.5px;
  color: var(--text-muted);
}

@media (max-width: 720px) {
  .download-grid {
    grid-template-columns: 1fr;
  }
}
</style>
