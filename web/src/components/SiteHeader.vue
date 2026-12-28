<script setup lang="ts">
import { REPO_URL } from "../services/releaseLoader";

const logoSrc = `${import.meta.env.BASE_URL}favicon.svg`;

defineProps<{
  theme: "light" | "dark";
}>();

defineEmits<{
  (e: "toggle-theme"): void;
}>();
</script>

<template>
  <header class="site-header">
    <div class="container header-inner">
      <a class="brand" href="#">
        <img :src="logoSrc" alt="Snow.Calendar" />
        <span>Snow.Calendar</span>
        <span class="brand-sub">中华农历</span>
      </a>

      <nav class="nav-links" aria-label="主导航">
        <a href="#calendar">在线万年历</a>
        <a href="#features">核心特性</a>
        <a href="#data">调休数据</a>
        <a href="#download">下载安装</a>
      </nav>

      <div class="header-actions">
        <button
          class="icon-btn"
          type="button"
          title="切换浅色/深色主题"
          aria-label="切换浅色/深色主题"
          @click="$emit('toggle-theme')"
        >
          <svg
            v-if="theme === 'dark'"
            viewBox="0 0 24 24"
            fill="none"
            stroke="currentColor"
            stroke-width="2"
            stroke-linecap="round"
            stroke-linejoin="round"
          >
            <circle cx="12" cy="12" r="4" />
            <path
              d="M12 2v2M12 20v2M4.93 4.93l1.41 1.41M17.66 17.66l1.41 1.41M2 12h2M20 12h2M6.34 17.66l-1.41 1.41M19.07 4.93l-1.41 1.41"
            />
          </svg>
          <svg
            v-else
            viewBox="0 0 24 24"
            fill="none"
            stroke="currentColor"
            stroke-width="2"
            stroke-linecap="round"
            stroke-linejoin="round"
          >
            <path d="M21 12.79A9 9 0 1 1 11.21 3 7 7 0 0 0 21 12.79z" />
          </svg>
        </button>

        <a
          class="icon-btn"
          :href="REPO_URL"
          target="_blank"
          rel="noopener noreferrer"
          title="查看 GitHub 仓库"
          aria-label="查看 GitHub 仓库"
        >
          <svg viewBox="0 0 24 24" fill="currentColor">
            <path
              d="M12 2C6.477 2 2 6.484 2 12.017c0 4.425 2.865 8.18 6.839 9.504.5.092.682-.217.682-.483 0-.237-.008-.868-.013-1.703-2.782.605-3.369-1.343-3.369-1.343-.454-1.158-1.11-1.466-1.11-1.466-.908-.62.069-.608.069-.608 1.003.07 1.53 1.032 1.53 1.032.892 1.53 2.341 1.088 2.91.832.092-.647.35-1.088.636-1.338-2.22-.253-4.555-1.113-4.555-4.951 0-1.093.39-1.988 1.029-2.688-.103-.253-.446-1.272.098-2.65 0 0 .84-.27 2.75 1.026A9.564 9.564 0 0 1 12 6.844a9.59 9.59 0 0 1 2.504.337c1.909-1.296 2.747-1.027 2.747-1.027.546 1.379.202 2.398.1 2.651.64.7 1.028 1.595 1.028 2.688 0 3.848-2.339 4.695-4.566 4.943.359.309.678.92.678 1.855 0 1.338-.012 2.419-.012 2.747 0 .268.18.58.688.482A10.02 10.02 0 0 0 22 12.017C22 6.484 17.522 2 12 2z"
            />
          </svg>
        </a>
      </div>
    </div>
  </header>
</template>

<style scoped>
.site-header {
  position: sticky;
  top: 0;
  z-index: 20;
  background: var(--bg-elevated);
  backdrop-filter: blur(18px);
  -webkit-backdrop-filter: blur(18px);
  border-bottom: 1px solid var(--border);
}

.header-inner {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 16px;
  height: 64px;
}

.brand {
  display: inline-flex;
  align-items: center;
  gap: 10px;
  font-weight: 700;
  font-size: 16px;
  letter-spacing: -0.01em;
}

.brand img {
  width: 28px;
  height: 28px;
  display: block;
}

.brand-sub {
  font-size: 12px;
  font-weight: 500;
  color: var(--text-secondary);
  padding: 2px 8px;
  border-radius: 999px;
  background: var(--bg-subtle);
}

.nav-links {
  display: flex;
  align-items: center;
  gap: 24px;
  font-size: 14px;
  color: var(--text-secondary);
}

.nav-links a:hover {
  color: var(--text);
}

.header-actions {
  display: flex;
  align-items: center;
  gap: 8px;
}

.icon-btn {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  width: 36px;
  height: 36px;
  border-radius: 10px;
  border: 1px solid var(--border);
  background: var(--bg-card);
  cursor: pointer;
  transition: border-color 0.16s ease, background 0.16s ease;
}

.icon-btn:hover {
  border-color: var(--border-strong);
  background: var(--bg-subtle);
}

.icon-btn svg {
  width: 18px;
  height: 18px;
}

@media (max-width: 720px) {
  .nav-links {
    display: none;
  }
}
</style>
