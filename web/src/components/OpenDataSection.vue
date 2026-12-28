<script setup lang="ts">
import { computed, ref, watch } from "vue";
import { formatDayRanges } from "../services/calendarEngine";
import type { CalendarConfigs } from "../types/calendar";

const props = defineProps<{
  configs: CalendarConfigs;
}>();

const HOLIDAY_URL = "https://snowchenlei.github.io/Calendar/config/holiday.json";
const WORKDAY_URL = "https://snowchenlei.github.io/Calendar/config/workday.json";

const copiedKey = ref<string>("");
const summaryYear = ref<number>(new Date().getFullYear());

const availableYearsDesc = computed(() => [...props.configs.allYears].reverse());

watch(
  () => props.configs.allYears,
  (years) => {
    if (years.length === 0) return;
    const currentYear = new Date().getFullYear();
    summaryYear.value = years.includes(currentYear) ? currentYear : years[years.length - 1];
  },
  { immediate: true }
);

const yearSummary = computed(() => {
  const yearStr = String(summaryYear.value);
  const holidayMonths = props.configs.holidays[yearStr] || {};
  const workdayMonths = props.configs.workdays[yearStr] || {};

  let holidayCount = 0;
  let workdayCount = 0;
  const rows: Array<{ month: number; holidayRange: string; workdayRange: string }> = [];

  for (let m = 1; m <= 12; m++) {
    const key = String(m);
    const hDays = Array.isArray(holidayMonths[key]) ? holidayMonths[key] : [];
    const wDays = Array.isArray(workdayMonths[key]) ? workdayMonths[key] : [];
    holidayCount += hDays.length;
    workdayCount += wDays.length;

    if (hDays.length > 0 || wDays.length > 0) {
      rows.push({
        month: m,
        holidayRange: formatDayRanges(hDays),
        workdayRange: formatDayRanges(wDays),
      });
    }
  }

  return { holidayCount, workdayCount, rows };
});

async function copyEndpoint(key: string, url: string) {
  try {
    await navigator.clipboard.writeText(url);
    copiedKey.value = key;
    setTimeout(() => {
      if (copiedKey.value === key) copiedKey.value = "";
    }, 1500);
  } catch {
    window.prompt("请复制以下地址：", url);
  }
}
</script>

<template>
  <section id="data" class="section">
    <div class="container">
      <div class="section-header">
        <div class="section-eyebrow">Open Data</div>
        <h2 class="section-title">法定调休 JSON 数据托管</h2>
        <p class="section-subtitle">
          由 GitHub Actions 在配置校验通过后自动发布至 GitHub Pages，URL 与代码分支名及仓库目录结构完全解耦，桌面端及其他项目均可直接读取。
        </p>
      </div>

      <div class="data-layout">
        <div class="panel">
          <div class="endpoint-list">
            <div class="endpoint-item">
              <div class="endpoint-top">
                <span class="endpoint-label">法定放假日（休）</span>
                <span class="day-badge holiday">holiday.json</span>
              </div>
              <code class="endpoint-url">{{ HOLIDAY_URL }}</code>
              <div class="endpoint-actions">
                <button
                  class="btn btn-secondary btn-sm"
                  type="button"
                  @click="copyEndpoint('holiday', HOLIDAY_URL)"
                >
                  {{ copiedKey === "holiday" ? "已复制" : "复制地址" }}
                </button>
                <a
                  class="btn btn-secondary btn-sm"
                  href="./config/holiday.json"
                  target="_blank"
                  rel="noopener noreferrer"
                >
                  查看原始 JSON
                </a>
              </div>
            </div>

            <div class="endpoint-item">
              <div class="endpoint-top">
                <span class="endpoint-label">调休补班日（班）</span>
                <span class="day-badge workday">workday.json</span>
              </div>
              <code class="endpoint-url">{{ WORKDAY_URL }}</code>
              <div class="endpoint-actions">
                <button
                  class="btn btn-secondary btn-sm"
                  type="button"
                  @click="copyEndpoint('workday', WORKDAY_URL)"
                >
                  {{ copiedKey === "workday" ? "已复制" : "复制地址" }}
                </button>
                <a
                  class="btn btn-secondary btn-sm"
                  href="./config/workday.json"
                  target="_blank"
                  rel="noopener noreferrer"
                >
                  查看原始 JSON
                </a>
              </div>
            </div>
          </div>

          <pre class="code-block"><code>{
  "2027": {
    "1": [1, 2, 3],
    "2": [5, 6, 7, 8, 9, 10, 11, 12, 13],
    "10": [1, 2, 3, 4, 5, 6, 7]
  }
}</code></pre>
        </div>

        <div class="panel">
          <div class="year-summary-header">
            <h3>年度调休速览</h3>
            <select
              v-if="availableYearsDesc.length > 0"
              v-model.number="summaryYear"
              class="cal-select"
              aria-label="选择年度速览年份"
            >
              <option v-for="y in availableYearsDesc" :key="y" :value="y">{{ y }} 年</option>
            </select>
          </div>

          <div class="stat-row">
            <div class="stat-box">
              <div class="stat-value holiday">
                {{ configs.loaded ? `${yearSummary.holidayCount} 天` : "—" }}
              </div>
              <div class="stat-label">法定放假日（含连休）</div>
            </div>
            <div class="stat-box">
              <div class="stat-value workday">
                {{ configs.loaded ? `${yearSummary.workdayCount} 天` : "—" }}
              </div>
              <div class="stat-label">周末调休补班日</div>
            </div>
          </div>

          <div class="month-list">
            <div v-if="yearSummary.rows.length === 0" class="month-row">
              <span class="month-name">—</span>
              <span>该年份暂无调休记录</span>
            </div>
            <div v-for="row in yearSummary.rows" :key="row.month" class="month-row">
              <span class="month-name">{{ row.month }} 月</span>
              <div class="month-tags">
                <span v-if="row.holidayRange" class="mini-chip holiday">
                  休：{{ row.holidayRange }}
                </span>
                <span v-if="row.workdayRange" class="mini-chip workday">
                  班：{{ row.workdayRange }}
                </span>
              </div>
            </div>
          </div>
        </div>
      </div>
    </div>
  </section>
</template>

<style scoped>
.data-layout {
  display: grid;
  grid-template-columns: minmax(0, 1.1fr) minmax(0, 0.9fr);
  gap: 20px;
  align-items: start;
}

.endpoint-list {
  display: flex;
  flex-direction: column;
  gap: 14px;
  margin-bottom: 18px;
}

.endpoint-item {
  padding: 14px;
  border-radius: 12px;
  background: var(--bg-subtle);
  border: 1px solid var(--border);
}

.endpoint-top {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 10px;
  margin-bottom: 6px;
}

.endpoint-label {
  font-size: 13.5px;
  font-weight: 600;
}

.endpoint-url {
  display: block;
  font-size: 12.5px;
  color: var(--text-secondary);
  word-break: break-all;
  margin-bottom: 10px;
}

.endpoint-actions {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
}

.code-block {
  margin: 0;
  padding: 14px 16px;
  border-radius: 12px;
  background: var(--bg-subtle);
  border: 1px solid var(--border);
  font-family: var(--font-mono);
  font-size: 12.5px;
  line-height: 1.55;
  overflow-x: auto;
  color: var(--text);
}

.year-summary-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  margin-bottom: 16px;
}

.year-summary-header h3 {
  margin: 0;
  font-size: 16px;
}

.stat-row {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 12px;
  margin-bottom: 16px;
}

.stat-box {
  padding: 14px;
  border-radius: 12px;
  background: var(--bg-subtle);
}

.stat-value {
  font-size: 24px;
  font-weight: 700;
  line-height: 1.2;
}

.stat-value.holiday {
  color: var(--holiday-text);
}

.stat-value.workday {
  color: var(--workday-text);
}

.stat-label {
  font-size: 12.5px;
  color: var(--text-secondary);
  margin-top: 4px;
}

.month-list {
  display: flex;
  flex-direction: column;
  gap: 8px;
  max-height: 290px;
  overflow-y: auto;
  padding-right: 4px;
}

.month-row {
  display: grid;
  grid-template-columns: 44px minmax(0, 1fr);
  gap: 10px;
  align-items: baseline;
  font-size: 13px;
  padding: 8px 10px;
  border-radius: 9px;
  background: var(--bg-subtle);
}

.month-name {
  font-weight: 600;
  color: var(--text);
}

.month-tags {
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
}

.mini-chip {
  display: inline-flex;
  align-items: center;
  gap: 4px;
  padding: 2px 7px;
  border-radius: 6px;
  font-size: 12px;
}

.mini-chip.holiday {
  background: var(--holiday-bg);
  color: var(--holiday-text);
}

.mini-chip.workday {
  background: var(--workday-bg);
  color: var(--workday-text);
}

@media (max-width: 860px) {
  .data-layout {
    grid-template-columns: 1fr;
  }
}
</style>
