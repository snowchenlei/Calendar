(() => {
  const REPO_SLUG = "snowchenlei/Calendar";
  const RELEASE_API = `https://api.github.com/repos/${REPO_SLUG}/releases/latest`;
  const FALLBACK_RELEASE_URL = `https://github.com/${REPO_SLUG}/releases/latest`;

  const WEEKDAYS_ZH = ["周日", "周一", "周二", "周三", "周四", "周五", "周六"];
  const LUNAR_DAYS = [
    "", "初一", "初二", "初三", "初四", "初五", "初六", "初七", "初八", "初九", "初十",
    "十一", "十二", "十三", "十四", "十五", "十六", "十七", "十八", "十九", "二十",
    "廿一", "廿二", "廿三", "廿四", "廿五", "廿六", "廿七", "廿八", "廿九", "三十"
  ];

  const today = new Date();
  const state = {
    viewYear: today.getFullYear(),
    viewMonth: today.getMonth() + 1,
    selected: new Date(today.getFullYear(), today.getMonth(), today.getDate()),
    holidays: {},
    workdays: {},
    minYear: null,
    maxYear: null,
    dataLoaded: false
  };

  let lunarFormatter = null;
  try {
    lunarFormatter = new Intl.DateTimeFormat("zh-CN-u-ca-chinese", {
      month: "long",
      day: "numeric"
    });
  } catch {
    lunarFormatter = null;
  }

  function initTheme() {
    const saved = localStorage.getItem("snow-calendar-theme");
    const preferredDark = window.matchMedia && window.matchMedia("(prefers-color-scheme: dark)").matches;
    const initial = saved || (preferredDark ? "dark" : "light");
    applyTheme(initial);

    const toggle = document.getElementById("themeToggle");
    if (toggle) {
      toggle.addEventListener("click", () => {
        const next = document.documentElement.dataset.theme === "dark" ? "light" : "dark";
        localStorage.setItem("snow-calendar-theme", next);
        applyTheme(next);
      });
    }
  }

  function applyTheme(theme) {
    document.documentElement.dataset.theme = theme;
    const sun = document.getElementById("iconSun");
    const moon = document.getElementById("iconMoon");
    if (sun && moon) {
      sun.style.display = theme === "dark" ? "block" : "none";
      moon.style.display = theme === "dark" ? "none" : "block";
    }
  }

  function getLunarInfo(date) {
    if (!lunarFormatter) {
      return { shortText: "", fullText: "" };
    }
    try {
      const parts = lunarFormatter.formatToParts(date);
      const monthPart = parts.find((p) => p.type === "month")?.value || "";
      const dayRaw = parts.find((p) => p.type === "day")?.value || "";
      const dayNum = parseInt(dayRaw, 10);
      const dayText = Number.isInteger(dayNum) && dayNum >= 1 && dayNum <= 30
        ? LUNAR_DAYS[dayNum]
        : dayRaw;

      const normalizedMonth = monthPart === "一月" ? "正月" : monthPart;
      const shortText = dayNum === 1 && normalizedMonth ? normalizedMonth : dayText;
      const fullText = normalizedMonth && dayText ? `农历 ${normalizedMonth}${dayText}` : "";
      return { shortText, fullText };
    } catch {
      return { shortText: "", fullText: "" };
    }
  }

  function isInSchedule(schedule, year, month, day) {
    const yearMap = schedule[String(year)];
    if (!yearMap) return false;
    const days = yearMap[String(month)];
    return Array.isArray(days) && days.includes(day);
  }

  function getDayType(date) {
    const y = date.getFullYear();
    const m = date.getMonth() + 1;
    const d = date.getDate();

    if (isInSchedule(state.holidays, y, m, d)) {
      return { kind: "holiday", label: "法定放假日 · 休", tag: "休" };
    }
    if (isInSchedule(state.workdays, y, m, d)) {
      return { kind: "workday", label: "调休补班日 · 班", tag: "班" };
    }
    const dow = date.getDay();
    if (dow === 0 || dow === 6) {
      return { kind: "weekend", label: "周末", tag: "" };
    }
    return { kind: "normal", label: "工作日", tag: "" };
  }

  function isSameDay(a, b) {
    return a.getFullYear() === b.getFullYear()
      && a.getMonth() === b.getMonth()
      && a.getDate() === b.getDate();
  }

  function populateSelects() {
    const yearSelect = document.getElementById("calYearSelect");
    const monthSelect = document.getElementById("calMonthSelect");
    if (!yearSelect || !monthSelect) return;

    const minY = Math.min(state.minYear || 2011, today.getFullYear() - 5);
    const maxY = Math.max(state.maxYear || today.getFullYear() + 1, today.getFullYear() + 2);

    yearSelect.innerHTML = "";
    for (let y = minY; y <= maxY; y++) {
      const opt = document.createElement("option");
      opt.value = String(y);
      opt.textContent = `${y} 年`;
      yearSelect.appendChild(opt);
    }

    monthSelect.innerHTML = "";
    for (let m = 1; m <= 12; m++) {
      const opt = document.createElement("option");
      opt.value = String(m);
      opt.textContent = `${m} 月`;
      monthSelect.appendChild(opt);
    }

    yearSelect.value = String(state.viewYear);
    monthSelect.value = String(state.viewMonth);
  }

  function renderSelectedBar() {
    const mainEl = document.getElementById("calSelectedMain");
    const subEl = document.getElementById("calSelectedSub");
    const badgeEl = document.getElementById("calSelectedBadge");
    if (!mainEl || !subEl || !badgeEl) return;

    const d = state.selected;
    const lunar = getLunarInfo(d);
    const type = getDayType(d);

    mainEl.textContent = `${d.getFullYear()}年${d.getMonth() + 1}月${d.getDate()}日 ${WEEKDAYS_ZH[d.getDay()]}`;
    subEl.textContent = lunar.fullText;
    badgeEl.textContent = type.label;
    badgeEl.className = `day-badge ${type.kind}`;
  }

  function renderCalendar() {
    const grid = document.getElementById("calDaysGrid");
    const yearSelect = document.getElementById("calYearSelect");
    const monthSelect = document.getElementById("calMonthSelect");
    if (!grid) return;

    if (yearSelect) yearSelect.value = String(state.viewYear);
    if (monthSelect) monthSelect.value = String(state.viewMonth);

    const firstOfMonth = new Date(state.viewYear, state.viewMonth - 1, 1);
    const mondayOffset = (firstOfMonth.getDay() + 6) % 7;
    const startDate = new Date(state.viewYear, state.viewMonth - 1, 1 - mondayOffset);

    grid.innerHTML = "";
    for (let i = 0; i < 42; i++) {
      const cellDate = new Date(startDate.getFullYear(), startDate.getMonth(), startDate.getDate() + i);
      const inCurrentMonth = cellDate.getMonth() + 1 === state.viewMonth;
      const type = getDayType(cellDate);
      const lunar = getLunarInfo(cellDate);

      const btn = document.createElement("button");
      btn.type = "button";
      btn.className = "cal-cell";
      if (!inCurrentMonth) btn.classList.add("outside");
      if (type.kind === "holiday") btn.classList.add("is-holiday");
      if (type.kind === "workday") btn.classList.add("is-workday");
      if (isSameDay(cellDate, today)) btn.classList.add("is-today");
      if (isSameDay(cellDate, state.selected)) btn.classList.add("is-selected");

      btn.setAttribute(
        "aria-label",
        `${cellDate.getFullYear()}年${cellDate.getMonth() + 1}月${cellDate.getDate()}日 ${type.label}`
      );

      if (type.tag) {
        const tagSpan = document.createElement("span");
        tagSpan.className = `cal-tag ${type.kind}`;
        tagSpan.textContent = type.tag;
        btn.appendChild(tagSpan);
      }

      const solarSpan = document.createElement("span");
      solarSpan.className = "cal-solar";
      solarSpan.textContent = String(cellDate.getDate());
      btn.appendChild(solarSpan);

      const lunarSpan = document.createElement("span");
      lunarSpan.className = "cal-lunar";
      lunarSpan.textContent = lunar.shortText;
      btn.appendChild(lunarSpan);

      btn.addEventListener("click", () => {
        state.selected = cellDate;
        if (!inCurrentMonth) {
          state.viewYear = cellDate.getFullYear();
          state.viewMonth = cellDate.getMonth() + 1;
        }
        renderCalendar();
      });

      grid.appendChild(btn);
    }

    renderSelectedBar();
  }

  function renderYearSummary(year) {
    const yearStr = String(year);
    const holidayMonths = state.holidays[yearStr] || {};
    const workdayMonths = state.workdays[yearStr] || {};

    let holidayCount = 0;
    let workdayCount = 0;
    const rows = [];

    for (let m = 1; m <= 12; m++) {
      const mKey = String(m);
      const hDays = Array.isArray(holidayMonths[mKey]) ? [...holidayMonths[mKey]].sort((a, b) => a - b) : [];
      const wDays = Array.isArray(workdayMonths[mKey]) ? [...workdayMonths[mKey]].sort((a, b) => a - b) : [];
      holidayCount += hDays.length;
      workdayCount += wDays.length;

      if (hDays.length > 0 || wDays.length > 0) {
        rows.push({ month: m, hDays, wDays });
      }
    }

    const hCountEl = document.getElementById("summaryHolidayCount");
    const wCountEl = document.getElementById("summaryWorkdayCount");
    const listEl = document.getElementById("summaryMonthList");

    if (hCountEl) hCountEl.textContent = `${holidayCount} 天`;
    if (wCountEl) wCountEl.textContent = `${workdayCount} 天`;
    if (!listEl) return;

    listEl.innerHTML = "";
    if (rows.length === 0) {
      const empty = document.createElement("div");
      empty.className = "month-row";
      empty.innerHTML = `<span class="month-name">—</span><span>该年份暂无调休记录</span>`;
      listEl.appendChild(empty);
      return;
    }

    for (const row of rows) {
      const rowEl = document.createElement("div");
      rowEl.className = "month-row";

      const monthEl = document.createElement("span");
      monthEl.className = "month-name";
      monthEl.textContent = `${row.month} 月`;

      const tagsEl = document.createElement("div");
      tagsEl.className = "month-tags";

      if (row.hDays.length > 0) {
        const chip = document.createElement("span");
        chip.className = "mini-chip holiday";
        chip.textContent = `休：${formatDayRanges(row.hDays)}`;
        tagsEl.appendChild(chip);
      }

      if (row.wDays.length > 0) {
        const chip = document.createElement("span");
        chip.className = "mini-chip workday";
        chip.textContent = `班：${formatDayRanges(row.wDays)}`;
        tagsEl.appendChild(chip);
      }

      rowEl.appendChild(monthEl);
      rowEl.appendChild(tagsEl);
      listEl.appendChild(rowEl);
    }
  }

  function formatDayRanges(days) {
    const unique = [...new Set(days)].sort((a, b) => a - b);
    const parts = [];
    let start = unique[0];
    let prev = unique[0];

    for (let i = 1; i <= unique.length; i++) {
      const cur = unique[i];
      if (cur === prev + 1) {
        prev = cur;
      } else {
        parts.push(start === prev ? `${start}日` : `${start}-${prev}日`);
        start = cur;
        prev = cur;
      }
    }
    return parts.join("、");
  }

  function bindCalendarControls() {
    const yearSelect = document.getElementById("calYearSelect");
    const monthSelect = document.getElementById("calMonthSelect");
    const prevBtn = document.getElementById("calPrevBtn");
    const nextBtn = document.getElementById("calNextBtn");
    const todayBtn = document.getElementById("calTodayBtn");

    yearSelect?.addEventListener("change", () => {
      state.viewYear = parseInt(yearSelect.value, 10);
      renderCalendar();
    });

    monthSelect?.addEventListener("change", () => {
      state.viewMonth = parseInt(monthSelect.value, 10);
      renderCalendar();
    });

    prevBtn?.addEventListener("click", () => {
      if (state.viewMonth === 1) {
        state.viewYear -= 1;
        state.viewMonth = 12;
      } else {
        state.viewMonth -= 1;
      }
      renderCalendar();
    });

    nextBtn?.addEventListener("click", () => {
      if (state.viewMonth === 12) {
        state.viewYear += 1;
        state.viewMonth = 1;
      } else {
        state.viewMonth += 1;
      }
      renderCalendar();
    });

    todayBtn?.addEventListener("click", () => {
      state.viewYear = today.getFullYear();
      state.viewMonth = today.getMonth() + 1;
      state.selected = new Date(today.getFullYear(), today.getMonth(), today.getDate());
      renderCalendar();
    });
  }

  function bindCopyButtons() {
    document.querySelectorAll("[data-copy-target]").forEach((btn) => {
      btn.addEventListener("click", async () => {
        const targetId = btn.getAttribute("data-copy-target");
        const el = targetId ? document.getElementById(targetId) : null;
        if (!el) return;
        const text = el.textContent?.trim() || "";
        try {
          await navigator.clipboard.writeText(text);
          const original = btn.textContent;
          btn.textContent = "已复制";
          setTimeout(() => {
            btn.textContent = original;
          }, 1500);
        } catch {
          window.prompt("请复制以下地址：", text);
        }
      });
    });
  }

  async function loadSchedules() {
    const statusEl = document.getElementById("calDataStatus");
    const coverageMetaEl = document.getElementById("heroCoverageMeta");
    const summarySelect = document.getElementById("summaryYearSelect");

    try {
      const [hRes, wRes] = await Promise.all([
        fetch("./config/holiday.json", { cache: "no-cache" }),
        fetch("./config/workday.json", { cache: "no-cache" })
      ]);

      if (!hRes.ok || !wRes.ok) {
        throw new Error(`HTTP ${hRes.status}/${wRes.status}`);
      }

      state.holidays = await hRes.json();
      state.workdays = await wRes.json();
      state.dataLoaded = true;

      const allYears = [...new Set([
        ...Object.keys(state.holidays),
        ...Object.keys(state.workdays)
      ])]
        .map((y) => parseInt(y, 10))
        .filter((y) => Number.isInteger(y))
        .sort((a, b) => a - b);

      if (allYears.length > 0) {
        state.minYear = allYears[0];
        state.maxYear = allYears[allYears.length - 1];
        const rangeText = `${state.minYear}–${state.maxYear} 年`;
        if (statusEl) {
          statusEl.textContent = `实时加载 ./config/*.json · 覆盖 ${rangeText}`;
        }
        if (coverageMetaEl) {
          coverageMetaEl.textContent = `覆盖 ${rangeText} 法定调休`;
        }

        if (summarySelect) {
          summarySelect.innerHTML = "";
          [...allYears].reverse().forEach((y) => {
            const opt = document.createElement("option");
            opt.value = String(y);
            opt.textContent = `${y} 年`;
            summarySelect.appendChild(opt);
          });

          const defaultSummaryYear = allYears.includes(today.getFullYear())
            ? today.getFullYear()
            : state.maxYear;
          summarySelect.value = String(defaultSummaryYear);
          renderYearSummary(defaultSummaryYear);

          summarySelect.addEventListener("change", () => {
            renderYearSummary(parseInt(summarySelect.value, 10));
          });
        }
      }

      populateSelects();
      renderCalendar();
    } catch {
      if (statusEl) {
        statusEl.textContent = "未能加载 ./config/*.json（部署到 GitHub Pages 后自动生效）";
      }
      renderCalendar();
    }
  }

  async function loadLatestRelease() {
    const heroPillText = document.getElementById("heroPillText");
    const heroDownloadBtn = document.getElementById("heroDownloadBtn");
    const installerBtn = document.getElementById("downloadInstallerBtn");
    const portableBtn = document.getElementById("downloadPortableBtn");
    const installerNote = document.getElementById("installerNote");
    const portableNote = document.getElementById("portableNote");

    try {
      const res = await fetch(RELEASE_API, {
        headers: { Accept: "application/vnd.github+json" }
      });
      if (!res.ok) return;
      const release = await res.json();
      const tag = release.tag_name || "";
      const assets = Array.isArray(release.assets) ? release.assets : [];

      const installerAsset = assets.find((a) => /Setup.*\.exe$/i.test(a.name));
      const portableAsset = assets.find((a) => /Portable.*\.zip$/i.test(a.name));

      if (tag && heroPillText) {
        heroPillText.textContent = `Windows 11 原生 WinUI 3 · 最新版本 ${tag}`;
      }

      if (installerAsset?.browser_download_url) {
        if (heroDownloadBtn) {
          heroDownloadBtn.href = installerAsset.browser_download_url;
          heroDownloadBtn.textContent = `下载 ${tag} 安装版`;
        }
        if (installerBtn) {
          installerBtn.href = installerAsset.browser_download_url;
        }
        if (installerNote) {
          installerNote.textContent = `${installerAsset.name} · ${formatSize(installerAsset.size)}`;
        }
      } else if (release.html_url && heroDownloadBtn) {
        heroDownloadBtn.href = release.html_url;
      }

      if (portableAsset?.browser_download_url) {
        if (portableBtn) {
          portableBtn.href = portableAsset.browser_download_url;
        }
        if (portableNote) {
          portableNote.textContent = `${portableAsset.name} · ${formatSize(portableAsset.size)}`;
        }
      }
    } catch {
      if (heroDownloadBtn) heroDownloadBtn.href = FALLBACK_RELEASE_URL;
    }
  }

  function formatSize(bytes) {
    if (!Number.isFinite(bytes) || bytes <= 0) return "";
    const mb = bytes / (1024 * 1024);
    return mb >= 1 ? `${mb.toFixed(1)} MB` : `${Math.round(bytes / 1024)} KB`;
  }

  initTheme();
  populateSelects();
  bindCalendarControls();
  bindCopyButtons();
  renderCalendar();
  loadSchedules();
  loadLatestRelease();
})();
