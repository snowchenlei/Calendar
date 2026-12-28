<script setup lang="ts">
import { computed, ref } from "vue";
import {
  buildMonthCells,
  getDayDetail,
  getHolidayJumpOptions,
  isSameDay,
  normalizeDate,
} from "../services/calendarEngine";
import type { CalendarCellData, CalendarConfigs } from "../types/calendar";

const props = defineProps<{
  configs: CalendarConfigs;
}>();

const today = normalizeDate(new Date());
const viewYear = ref(today.getFullYear());
const viewMonth = ref(today.getMonth() + 1);
const selectedDate = ref(new Date(today.getTime()));
const weekStartsOnMonday = ref(true);
const selectedHolidayJump = ref("");

const yearOptions = computed(() => {
  const list: number[] = [];
  for (let y = 1901; y <= 2100; y++) {
    list.push(y);
  }
  return list;
});

const monthOptions = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12];

const weekdayHeaders = computed(() =>
  weekStartsOnMonday.value
    ? [
        { label: "一", weekend: false },
        { label: "二", weekend: false },
        { label: "三", weekend: false },
        { label: "四", weekend: false },
        { label: "五", weekend: false },
        { label: "六", weekend: true },
        { label: "日", weekend: true },
      ]
    : [
        { label: "日", weekend: true },
        { label: "一", weekend: false },
        { label: "二", weekend: false },
        { label: "三", weekend: false },
        { label: "四", weekend: false },
        { label: "五", weekend: false },
        { label: "六", weekend: true },
      ]
);

const holidayJumpOptions = computed(() => getHolidayJumpOptions(viewYear.value));

const cells = computed(() =>
  buildMonthCells(
    viewYear.value,
    viewMonth.value,
    props.configs,
    weekStartsOnMonday.value,
    today
  )
);

const detail = computed(() => getDayDetail(selectedDate.value, props.configs, today));

const dataStatusText = computed(() => {
  if (props.configs.loaded && props.configs.minYear && props.configs.maxYear) {
    return `实时加载 ./config/*.json · 覆盖 ${props.configs.minYear}–${props.configs.maxYear} 年调休`;
  }
  return "已内置完整公农历与节气引擎";
});

function selectCell(cell: CalendarCellData) {
  selectedDate.value = cell.date;
  selectedHolidayJump.value = "";
  if (!cell.inCurrentMonth) {
    viewYear.value = cell.year;
    viewMonth.value = cell.month;
  }
}

function prevMonth() {
  selectedHolidayJump.value = "";
  if (viewMonth.value === 1) {
    if (viewYear.value > 1901) {
      viewYear.value -= 1;
      viewMonth.value = 12;
    }
  } else {
    viewMonth.value -= 1;
  }
}

function nextMonth() {
  selectedHolidayJump.value = "";
  if (viewMonth.value === 12) {
    if (viewYear.value < 2100) {
      viewYear.value += 1;
      viewMonth.value = 1;
    }
  } else {
    viewMonth.value += 1;
  }
}

function goToday() {
  selectedHolidayJump.value = "";
  viewYear.value = today.getFullYear();
  viewMonth.value = today.getMonth() + 1;
  selectedDate.value = new Date(today.getTime());
}

function onHolidayJumpChange() {
  if (!selectedHolidayJump.value) return;
  const target = holidayJumpOptions.value.find((item) => item.id === selectedHolidayJump.value);
  if (!target) return;
  viewYear.value = target.date.getFullYear();
  viewMonth.value = target.date.getMonth() + 1;
  selectedDate.value = new Date(target.date.getTime());
}
</script>

<template>
  <div class="almanac-shell" aria-label="交互式中华万年历">
    <!-- Left: Month Grid -->
    <div class="almanac-main">
      <div class="cal-toolbar">
        <div class="cal-selects">
          <select v-model.number="viewYear" class="cal-select" aria-label="选择年份">
            <option v-for="y in yearOptions" :key="y" :value="y">{{ y }} 年</option>
          </select>
          <select v-model.number="viewMonth" class="cal-select" aria-label="选择月份">
            <option v-for="m in monthOptions" :key="m" :value="m">{{ m }} 月</option>
          </select>
          <select
            v-model="selectedHolidayJump"
            class="cal-select holiday-select"
            aria-label="节日快速跳转"
            @change="onHolidayJumpChange"
          >
            <option value="">节日跳转</option>
            <option v-for="opt in holidayJumpOptions" :key="opt.id" :value="opt.id">
              {{ opt.label }}（{{ opt.date.getMonth() + 1 }}/{{ opt.date.getDate() }}）
            </option>
          </select>
        </div>

        <div class="cal-nav">
          <button
            class="cal-nav-btn"
            type="button"
            :title="weekStartsOnMonday ? '当前周一为首，点击切换周日为首' : '当前周日为首，点击切换周一为首'"
            @click="weekStartsOnMonday = !weekStartsOnMonday"
          >
            {{ weekStartsOnMonday ? "周一始" : "周日始" }}
          </button>
          <button class="cal-nav-btn" type="button" title="上个月" aria-label="上个月" @click="prevMonth">
            ‹
          </button>
          <button class="cal-nav-btn" type="button" @click="goToday">今天</button>
          <button class="cal-nav-btn" type="button" title="下个月" aria-label="下个月" @click="nextMonth">
            ›
          </button>
        </div>
      </div>

      <div class="cal-weekdays" aria-hidden="true">
        <div
          v-for="item in weekdayHeaders"
          :key="item.label"
          class="cal-weekday"
          :class="{ weekend: item.weekend }"
        >
          {{ item.label }}
        </div>
      </div>

      <div class="cal-days">
        <button
          v-for="cell in cells"
          :key="cell.key"
          type="button"
          class="cal-cell"
          :class="{
            outside: !cell.inCurrentMonth,
            'is-holiday': cell.schedule.kind === 'holiday',
            'is-workday': cell.schedule.kind === 'workday',
            'is-weekend': cell.isWeekend && cell.schedule.kind === 'weekend',
            'is-today': cell.isToday,
            'is-selected': isSameDay(cell.date, selectedDate),
          }"
          :aria-label="`${cell.year}年${cell.month}月${cell.day}日 ${cell.subtitle} ${cell.schedule.label}`"
          @click="selectCell(cell)"
        >
          <span v-if="cell.schedule.tag" class="cal-tag" :class="cell.schedule.kind">
            {{ cell.schedule.tag }}
          </span>
          <span class="cal-solar">{{ cell.day }}</span>
          <span class="cal-lunar" :class="`kind-${cell.subtitleKind}`">
            {{ cell.subtitle }}
          </span>
        </button>
      </div>

      <div class="cal-footer">
        <span>{{ dataStatusText }}</span>
        <a href="#data">查看 JSON 接口 →</a>
      </div>
    </div>

    <!-- Right: Day Almanac Detail -->
    <aside class="almanac-detail" aria-label="选中日期详细信息">
      <div class="detail-top">
        <div class="detail-header-row">
          <span class="detail-solar-header">{{ detail.solarHeaderText }}</span>
          <span class="day-badge" :class="detail.schedule.kind">{{ detail.schedule.label }}</span>
        </div>

        <div class="detail-hero">
          <div class="detail-day-number">{{ detail.day }}</div>
          <div class="detail-lunar-block">
            <div class="detail-lunar-main">{{ detail.lunarMonthDayText }}</div>
            <div class="detail-lunar-ganzhi">{{ detail.ganZhiText }}</div>
            <div class="detail-offset">{{ detail.offsetFromTodayText }}</div>
          </div>
        </div>

        <div v-if="detail.allHolidays.length > 0 || detail.solarTerm" class="detail-tags">
          <span v-if="detail.solarTerm" class="detail-chip term">节气 · {{ detail.solarTerm }}</span>
          <span v-for="name in detail.allHolidays" :key="name" class="detail-chip holiday">
            {{ name }}
          </span>
        </div>
      </div>

      <div class="detail-term-box">
        <span class="detail-term-label">二十四节气</span>
        <span class="detail-term-value">{{ detail.solarTermProgress }}</span>
      </div>

      <div class="detail-grid">
        <div class="detail-item">
          <span class="detail-label">生肖</span>
          <span class="detail-value">{{ detail.animal }}</span>
        </div>
        <div class="detail-item">
          <span class="detail-label">星座</span>
          <span class="detail-value">{{ detail.solarConstellation }}</span>
        </div>
        <div class="detail-item">
          <span class="detail-label">年纳音</span>
          <span class="detail-value">{{ detail.yearNaYin }}</span>
        </div>
        <div class="detail-item">
          <span class="detail-label">二十八宿</span>
          <span class="detail-value">{{ detail.twentyEightStar }}</span>
        </div>
        <div class="detail-item">
          <span class="detail-label">月纳音</span>
          <span class="detail-value">{{ detail.monthNaYin }}</span>
        </div>
        <div class="detail-item">
          <span class="detail-label">星宫</span>
          <span class="detail-value">{{ detail.solarPalace }}</span>
        </div>
        <div class="detail-item">
          <span class="detail-label">日纳音</span>
          <span class="detail-value">{{ detail.dayNaYin }}</span>
        </div>
        <div class="detail-item">
          <span class="detail-label">守护行星</span>
          <span class="detail-value">{{ detail.solarPlanet }}</span>
        </div>
      </div>
    </aside>
  </div>
</template>

<style scoped>
.almanac-shell {
  display: grid;
  grid-template-columns: minmax(0, 1.32fr) minmax(300px, 0.88fr);
  background: var(--bg-card);
  border: 1px solid var(--border);
  border-radius: var(--radius-lg);
  box-shadow: var(--shadow-md);
  overflow: hidden;
}

.almanac-main {
  padding: 20px;
}

.cal-toolbar {
  display: flex;
  align-items: center;
  justify-content: space-between;
  flex-wrap: wrap;
  gap: 10px;
  margin-bottom: 14px;
}

.cal-selects {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 8px;
}

.holiday-select {
  max-width: 158px;
}

.cal-nav {
  display: flex;
  align-items: center;
  gap: 6px;
}

.cal-nav-btn {
  height: 32px;
  min-width: 32px;
  padding: 0 9px;
  border-radius: 8px;
  border: 1px solid var(--border);
  background: var(--bg-card);
  font-size: 13px;
  font-weight: 500;
  cursor: pointer;
  transition: background 0.14s ease, border-color 0.14s ease;
}

.cal-nav-btn:hover {
  background: var(--bg-subtle);
  border-color: var(--border-strong);
}

.cal-weekdays,
.cal-days {
  display: grid;
  grid-template-columns: repeat(7, minmax(0, 1fr));
  gap: 5px;
}

.cal-weekdays {
  margin-bottom: 6px;
}

.cal-weekday {
  text-align: center;
  font-size: 12.5px;
  font-weight: 600;
  color: var(--text-muted);
  padding: 5px 0;
}

.cal-weekday.weekend {
  color: var(--accent);
}

.cal-cell {
  position: relative;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  min-height: 60px;
  padding: 6px 3px;
  border-radius: 10px;
  border: 1px solid transparent;
  background: transparent;
  cursor: pointer;
  transition: background 0.14s ease, border-color 0.14s ease;
}

.cal-cell:hover {
  background: var(--bg-subtle);
}

.cal-cell.outside {
  opacity: 0.36;
}

.cal-cell.is-holiday {
  background: var(--holiday-bg);
}

.cal-cell.is-workday {
  background: var(--workday-bg);
}

.cal-cell.is-weekend .cal-solar {
  color: var(--accent);
}

.cal-cell.is-selected {
  border-color: var(--accent);
  box-shadow: inset 0 0 0 1px var(--accent);
}

.cal-cell.is-today {
  background: var(--accent);
  color: #ffffff;
}

.cal-cell.is-today .cal-solar,
.cal-cell.is-today .cal-lunar {
  color: #ffffff;
}

.cal-cell.is-today .cal-lunar {
  opacity: 0.92;
}

.cal-cell.is-today .cal-tag {
  background: rgba(255, 255, 255, 0.24);
  color: #ffffff;
}

.cal-solar {
  font-size: 15.5px;
  font-weight: 600;
  line-height: 1.25;
}

.cal-lunar {
  font-size: 11px;
  color: var(--text-muted);
  line-height: 1.25;
  margin-top: 2px;
  max-width: 100%;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.cal-lunar.kind-holiday {
  color: var(--holiday-text);
  font-weight: 600;
}

.cal-lunar.kind-term {
  color: var(--term-text);
  font-weight: 600;
}

.cal-tag {
  position: absolute;
  top: 4px;
  right: 4px;
  font-size: 9.5px;
  font-weight: 700;
  line-height: 1;
  padding: 2px 3.5px;
  border-radius: 4px;
}

.cal-tag.holiday {
  color: var(--holiday-text);
}

.cal-tag.workday {
  color: var(--workday-text);
}

.cal-footer {
  display: flex;
  align-items: center;
  justify-content: space-between;
  flex-wrap: wrap;
  gap: 8px;
  margin-top: 14px;
  padding-top: 12px;
  border-top: 1px solid var(--border);
  font-size: 12px;
  color: var(--text-muted);
}

.cal-footer a:hover {
  color: var(--accent);
}

/* Detail Sidebar */
.almanac-detail {
  display: flex;
  flex-direction: column;
  gap: 14px;
  padding: 20px;
  background: var(--bg-subtle);
  border-left: 1px solid var(--border);
}

.detail-header-row {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
  margin-bottom: 14px;
}

.detail-solar-header {
  font-size: 13.5px;
  font-weight: 600;
  color: var(--text-secondary);
}

.detail-hero {
  display: flex;
  align-items: center;
  gap: 16px;
}

.detail-day-number {
  min-width: 72px;
  height: 72px;
  display: flex;
  align-items: center;
  justify-content: center;
  border-radius: 16px;
  background: var(--accent);
  color: #ffffff;
  font-size: 36px;
  font-weight: 700;
  line-height: 1;
  box-shadow: 0 8px 20px rgba(200, 62, 55, 0.24);
}

.detail-lunar-block {
  min-width: 0;
}

.detail-lunar-main {
  font-size: 20px;
  font-weight: 700;
  line-height: 1.25;
}

.detail-lunar-ganzhi {
  font-size: 13px;
  color: var(--text-secondary);
  margin-top: 3px;
}

.detail-offset {
  font-size: 12px;
  color: var(--text-muted);
  margin-top: 2px;
}

.detail-tags {
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
  margin-top: 12px;
}

.detail-chip {
  display: inline-flex;
  align-items: center;
  padding: 3px 9px;
  border-radius: 999px;
  font-size: 12px;
  font-weight: 600;
}

.detail-chip.holiday {
  background: var(--holiday-bg);
  color: var(--holiday-text);
}

.detail-chip.term {
  background: rgba(15, 118, 110, 0.14);
  color: var(--term-text);
}

.detail-term-box {
  display: flex;
  flex-direction: column;
  gap: 3px;
  padding: 11px 13px;
  border-radius: 12px;
  background: var(--bg-card);
  border: 1px solid var(--border);
}

.detail-term-label {
  font-size: 11.5px;
  font-weight: 600;
  color: var(--text-muted);
}

.detail-term-value {
  font-size: 13px;
  font-weight: 500;
  color: var(--text);
}

.detail-grid {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 9px;
}

.detail-item {
  display: flex;
  flex-direction: column;
  gap: 2px;
  padding: 9px 11px;
  border-radius: 10px;
  background: var(--bg-card);
  border: 1px solid var(--border);
}

.detail-label {
  font-size: 11.5px;
  color: var(--text-muted);
}

.detail-value {
  font-size: 13.5px;
  font-weight: 600;
  color: var(--text);
}

@media (max-width: 960px) {
  .almanac-shell {
    grid-template-columns: 1fr;
  }

  .almanac-detail {
    border-left: none;
    border-top: 1px solid var(--border);
  }
}

@media (max-width: 520px) {
  .almanac-main,
  .almanac-detail {
    padding: 14px;
  }

  .cal-cell {
    min-height: 52px;
  }
}
</style>
