import { LunarDay, SolarDay, SolarTerm } from "tyme4ts";
import type {
  CalendarCellData,
  CalendarConfigs,
  DayDetailInfo,
  DayScheduleInfo,
  HolidayJumpOption,
  ScheduleMap,
} from "../types/calendar";

const WEEKDAYS_ZH = ["星期日", "星期一", "星期二", "星期三", "星期四", "星期五", "星期六"];

const BIRTH_STONES = [
  "钻石",
  "蓝宝石",
  "玛瑙",
  "珍珠",
  "红宝石",
  "红条纹玛瑙",
  "蓝宝石",
  "猫眼石",
  "黄宝石",
  "土耳其玉",
  "紫水晶",
  "月长石，血石",
];

const PALACES = ["始宫", "续宫", "果宫"];

const PLANETS = [
  "火星",
  "金星",
  "水星",
  "月亮",
  "太阳",
  "水星",
  "金星",
  "火星",
  "木星",
  "土星",
  "天王星&土星",
  "木星&海王星",
];

export function isSameDay(a: Date, b: Date): boolean {
  return (
    a.getFullYear() === b.getFullYear() &&
    a.getMonth() === b.getMonth() &&
    a.getDate() === b.getDate()
  );
}

export function normalizeDate(d: Date): Date {
  return new Date(d.getFullYear(), d.getMonth(), d.getDate());
}

function isInSchedule(schedule: ScheduleMap, year: number, month: number, day: number): boolean {
  const yearMap = schedule[String(year)];
  if (!yearMap) return false;
  const days = yearMap[String(month)];
  return Array.isArray(days) && days.includes(day);
}

export function getDaySchedule(date: Date, configs: CalendarConfigs): DayScheduleInfo {
  const y = date.getFullYear();
  const m = date.getMonth() + 1;
  const d = date.getDate();

  if (isInSchedule(configs.holidays, y, m, d)) {
    return { kind: "holiday", label: "法定放假日 · 休", tag: "休" };
  }
  if (isInSchedule(configs.workdays, y, m, d)) {
    return { kind: "workday", label: "调休补班日 · 班", tag: "班" };
  }
  const dow = date.getDay();
  if (dow === 0 || dow === 6) {
    return { kind: "weekend", label: "周末", tag: "" };
  }
  return { kind: "normal", label: "工作日", tag: "" };
}

/**
 * 与 Snow.Calendar.Common.DayHelper.CompareWeekDayHoliday 保持一致：
 * WeekDay 1=周日, 2=周一 ... 7=周六
 */
function matchWeekHoliday(date: Date, month: number, weekAtMonth: number, weekDay: number): boolean {
  if (date.getMonth() + 1 !== month) return false;
  const currentDayNum = date.getDay() + 1;
  if (currentDayNum !== weekDay) return false;

  const firstDay = new Date(date.getFullYear(), date.getMonth(), 1);
  const firstWeekday = firstDay.getDay() + 1;
  const firstWeekEndDay = 7 - firstWeekday + 1;

  if (firstWeekday > weekDay) {
    return (weekAtMonth - 1) * 7 + weekDay + firstWeekEndDay === date.getDate();
  }
  return weekDay + firstWeekEndDay + (weekAtMonth - 2) * 7 === date.getDate();
}

function resolveShortName(shortName: string | undefined, fullName: string): string {
  const trimmedShort = shortName?.trim();
  return trimmedShort || fullName.trim();
}

function getMatchedHolidays(
  date: Date,
  lunarMonth: number,
  lunarDay: number,
  isLeapLunarMonth: boolean,
  configs: CalendarConfigs
): { primary: string[]; primaryShort: string[]; all: string[] } {
  const primary: string[] = [];
  const primaryShort: string[] = [];
  const all: string[] = [];
  const month = date.getMonth() + 1;
  const day = date.getDate();

  const pushUnique = (target: string[], name: string) => {
    const trimmed = name.trim();
    if (trimmed && !target.includes(trimmed)) {
      target.push(trimmed);
    }
  };

  for (const rule of configs.solarHolidays) {
    if (rule.Month === month && rule.Day === day) {
      pushUnique(all, rule.HolidayName);
      if (rule.DefaultEnabled) {
        pushUnique(primary, rule.HolidayName);
        pushUnique(primaryShort, resolveShortName(rule.ShortName, rule.HolidayName));
      }
    }
  }

  if (!isLeapLunarMonth) {
    for (const rule of configs.lunarHolidays) {
      if (rule.Month === lunarMonth && rule.Day === lunarDay) {
        pushUnique(all, rule.HolidayName);
        if (rule.DefaultEnabled) {
          pushUnique(primary, rule.HolidayName);
          pushUnique(primaryShort, resolveShortName(rule.ShortName, rule.HolidayName));
        }
      }
    }
  }

  for (const rule of configs.weekHolidays) {
    if (matchWeekHoliday(date, rule.Month, rule.WeekAtMonth, rule.WeekDay)) {
      pushUnique(all, rule.HolidayName);
      if (rule.DefaultEnabled) {
        pushUnique(primary, rule.HolidayName);
        pushUnique(primaryShort, resolveShortName(rule.ShortName, rule.HolidayName));
      }
    }
  }

  return { primary, primaryShort, all };
}

function getMonthDaysCount(year: number, month: number): number {
  return new Date(year, month, 0).getDate();
}

export function buildMonthCells(
  viewYear: number,
  viewMonth: number,
  configs: CalendarConfigs,
  weekStartsOnMonday: boolean,
  today: Date
): CalendarCellData[] {
  const firstOfMonth = new Date(viewYear, viewMonth - 1, 1);
  const startOffset = weekStartsOnMonday
    ? (firstOfMonth.getDay() + 6) % 7
    : firstOfMonth.getDay();
  const startDate = new Date(viewYear, viewMonth - 1, 1 - startOffset);

  const cells: CalendarCellData[] = [];
  for (let i = 0; i < 42; i++) {
    const cellDate = new Date(
      startDate.getFullYear(),
      startDate.getMonth(),
      startDate.getDate() + i
    );
    const year = cellDate.getFullYear();
    const month = cellDate.getMonth() + 1;
    const day = cellDate.getDate();

    const solarDay = SolarDay.fromYmd(year, month, day);
    const lunarDayObj = solarDay.getLunarDay();
    const lunarMonthObj = lunarDayObj.getLunarMonth();
    const termDay = solarDay.getTermDay();
    const solarTerm = termDay.getDayIndex() === 0 ? termDay.getSolarTerm().getName() : "";

    const lunarMonthName = lunarMonthObj.getName(); // 例如 "正月"、"闰六月"
    const lunarDayName = lunarDayObj.getName(); // 例如 "初一"、"十五"
    const lunarShort = lunarDayObj.getDay() === 1 ? lunarMonthName : lunarDayName;

    const { primary, primaryShort } = getMatchedHolidays(
      cellDate,
      lunarMonthObj.getMonth(),
      lunarDayObj.getDay(),
      lunarMonthObj.isLeap(),
      configs
    );
    const primaryHoliday = primary[0] || "";
    const primaryHolidayShort = primaryShort[0] || primaryHoliday;

    let subtitle = lunarShort;
    let subtitleKind: "holiday" | "term" | "lunar" = "lunar";
    if (primaryHolidayShort) {
      subtitle = primaryHolidayShort;
      subtitleKind = "holiday";
    } else if (solarTerm) {
      subtitle = solarTerm;
      subtitleKind = "term";
    }

    const dow = cellDate.getDay();
    cells.push({
      key: `${year}-${month}-${day}`,
      date: cellDate,
      year,
      month,
      day,
      inCurrentMonth: month === viewMonth,
      isToday: isSameDay(cellDate, today),
      isWeekend: dow === 0 || dow === 6,
      schedule: getDaySchedule(cellDate, configs),
      subtitle,
      subtitleKind,
      lunarShort,
      solarTerm,
      primaryHoliday,
    });
  }

  return cells;
}

export function getDayDetail(date: Date, configs: CalendarConfigs, today: Date): DayDetailInfo {
  const year = date.getFullYear();
  const month = date.getMonth() + 1;
  const day = date.getDate();

  const solarDay = SolarDay.fromYmd(year, month, day);
  const lunarDayObj = solarDay.getLunarDay();
  const lunarMonthObj = lunarDayObj.getLunarMonth();
  const lunarYearObj = lunarMonthObj.getLunarYear();

  const yearCycle = lunarYearObj.getSixtyCycle();
  const monthCycle = lunarMonthObj.getSixtyCycle();
  const dayCycle = lunarDayObj.getSixtyCycle();

  const animal = yearCycle.getEarthBranch().getZodiac().getName();
  const lunarMonthText = lunarMonthObj.getName();
  const lunarDayText = lunarDayObj.getName();
  const lunarMonthDayText = `${lunarMonthText}${lunarDayText}`;

  const constellation = solarDay.getConstellation();
  const cIdx = constellation.getIndex();
  const star = lunarDayObj.getTwentyEightStar();
  const twentyEightStar = `${star.getName()}${star.getSevenStar().getName()}${star.getAnimal().getName()}`;

  const termDay = solarDay.getTermDay();
  const currentTerm = termDay.getSolarTerm();
  const nextTerm = currentTerm.next(1);
  const daysToNext = nextTerm.getSolarDay().subtract(solarDay);
  const solarTerm = termDay.getDayIndex() === 0 ? currentTerm.getName() : "";
  const solarTermProgress = `${currentTerm.getName()} 第${termDay.getDayIndex() + 1}天（距「${nextTerm.getName()}」还有 ${daysToNext} 天）`;

  const { primary, all } = getMatchedHolidays(
    date,
    lunarMonthObj.getMonth(),
    lunarDayObj.getDay(),
    lunarMonthObj.isLeap(),
    configs
  );

  const todayNorm = normalizeDate(today);
  const targetNorm = normalizeDate(date);
  const offsetFromToday = Math.round(
    (targetNorm.getTime() - todayNorm.getTime()) / (24 * 60 * 60 * 1000)
  );
  let offsetFromTodayText = "今天";
  if (offsetFromToday > 0) {
    offsetFromTodayText = `距今天还有 ${offsetFromToday} 天`;
  } else if (offsetFromToday < 0) {
    offsetFromTodayText = `距今天已过去 ${Math.abs(offsetFromToday)} 天`;
  }

  const isBigSolarMonth = getMonthDaysCount(year, month) === 31;
  const weekdayText = WEEKDAYS_ZH[date.getDay()];

  return {
    date,
    year,
    month,
    day,
    isBigSolarMonth,
    weekdayText,
    solarDateText: `${year}年${String(month).padStart(2, "0")}月${String(day).padStart(2, "0")}日`,
    solarHeaderText: `${year}年${month}月（${isBigSolarMonth ? "大" : "小"}） ${weekdayText}`,
    lunarFullText: `${yearCycle.getName()}（${animal}）年 ${lunarMonthDayText}`,
    lunarShortText: `农历 ${lunarMonthDayText}`,
    lunarMonthDayText,
    ganZhiText: `${yearCycle.getName()}年 ${monthCycle.getName()}月 ${dayCycle.getName()}日`,
    yearSexagenary: yearCycle.getName(),
    monthSexagenary: monthCycle.getName(),
    daySexagenary: dayCycle.getName(),
    animal,
    yearNaYin: yearCycle.getSound().getName(),
    monthNaYin: monthCycle.getSound().getName(),
    dayNaYin: dayCycle.getSound().getName(),
    solarConstellation: `${constellation.getName()}座`,
    solarBirthStone: BIRTH_STONES[cIdx] || "",
    solarPalace: PALACES[cIdx % 3] || "",
    solarPlanet: PLANETS[cIdx] || "",
    twentyEightStar,
    solarTerm,
    solarTermProgress,
    holidays: primary,
    allHolidays: all,
    schedule: getDaySchedule(date, configs),
    offsetFromToday,
    offsetFromTodayText,
  };
}

export function getHolidayJumpOptions(year: number): HolidayJumpOption[] {
  const options: HolidayJumpOption[] = [
    { id: "new-year", label: "元旦", date: new Date(year, 0, 1) },
  ];

  const tryAddLunar = (id: string, label: string, lunarMonth: number, lunarDay: number) => {
    try {
      const sd = LunarDay.fromYmd(year, lunarMonth, lunarDay).getSolarDay();
      options.push({
        id,
        label,
        date: new Date(sd.getYear(), sd.getMonth() - 1, sd.getDay()),
      });
    } catch {
      // 忽略超出库范围的年份
    }
  };

  tryAddLunar("spring-festival", "春节", 1, 1);
  tryAddLunar("lantern-festival", "元宵节", 1, 15);

  try {
    const qingming = SolarTerm.fromName(year, "清明").getSolarDay();
    options.push({
      id: "qingming",
      label: "清明节",
      date: new Date(qingming.getYear(), qingming.getMonth() - 1, qingming.getDay()),
    });
  } catch {
    // 忽略
  }

  options.push({ id: "labor-day", label: "劳动节", date: new Date(year, 4, 1) });
  tryAddLunar("dragon-boat", "端午节", 5, 5);
  tryAddLunar("qixi", "七夕节", 7, 7);
  tryAddLunar("mid-autumn", "中秋节", 8, 15);
  options.push({ id: "national-day", label: "国庆节", date: new Date(year, 9, 1) });
  tryAddLunar("double-ninth", "重阳节", 9, 9);

  return options.sort((a, b) => a.date.getTime() - b.date.getTime());
}

export function formatDayRanges(days: number[]): string {
  const unique = Array.from(new Set(days)).sort((a, b) => a - b);
  if (unique.length === 0) return "";
  const parts: string[] = [];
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
