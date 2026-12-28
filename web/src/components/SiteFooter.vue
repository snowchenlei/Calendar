<script setup lang="ts">
import { REPO_URL } from "../services/releaseLoader";
</script>

<template>
  <footer class="site-footer">
    <div class="container footer-inner">
      <div>Snow.Calendar（中华农历） · 开源万年历与 Windows 桌面调休工具</div>
      <div class="footer-links">
        <a :href="REPO_URL" target="_blank" rel="noopener noreferrer">GitHub</a>
        <a :href="`${REPO_URL}/releases`" target="_blank" rel="noopener noreferrer">版本发布</a>
        <a :href="`${REPO_URL}/issues`" target="_blank" rel="noopener noreferrer">问题反馈</a>
        <a href="./config/holiday.json" target="_blank" rel="noopener noreferrer">holiday.json</a>
        <a href="./config/workday.json" target="_blank" rel="noopener noreferrer">workday.json</a>
      </div>
    </div>
  </footer>
</template>

<style scoped>
.site-footer {
  border-top: 1px solid var(--border);
  padding: 28px 0 40px;
  font-size: 13px;
  color: var(--text-muted);
}

.footer-inner {
  display: flex;
  align-items: center;
  justify-content: space-between;
  flex-wrap: wrap;
  gap: 12px;
}

.footer-links {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 16px;
}

.footer-links a:hover {
  color: var(--text);
}
</style>
