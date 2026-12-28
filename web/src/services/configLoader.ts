import type {
  CalendarConfigs,
  ScheduleMap,
  SolarOrLunarHolidayRule,
  WeekHolidayRule,
} from "../types/calendar";

async function fetchJson<T>(url: string, fallback: T): Promise<{ ok: boolean; data: T }> {
  try {
    const res = await fetch(url, { cache: "no-cache" });
    if (!res.ok) {
      return { ok: false, data: fallback };
    }
    const data = (await res.json()) as T;
    return { ok: true, data };
  } catch {
    return { ok: false, data: fallback };
  }
}

export function createEmptyConfigs(): CalendarConfigs {
  return {
    holidays: {},
    workdays: {},
    solarHolidays: [],
    lunarHolidays: [],
    weekHolidays: [],
    minYear: null,
    maxYear: null,
    allYears: [],
    loaded: false,
  };
}

export async function loadCalendarConfigs(): Promise<CalendarConfigs> {
  const [holidaysRes, workdaysRes, solarRes, lunarRes, weekRes] = await Promise.all([
    fetchJson<ScheduleMap>("./config/holiday.json", {}),
    fetchJson<ScheduleMap>("./config/workday.json", {}),
    fetchJson<SolarOrLunarHolidayRule[]>("./config/solarHoliday.json", []),
    fetchJson<SolarOrLunarHolidayRule[]>("./config/lunarHoliday.json", []),
    fetchJson<WeekHolidayRule[]>("./config/weekHoliday.json", []),
  ]);

  const allYears = Array.from(
    new Set([...Object.keys(holidaysRes.data), ...Object.keys(workdaysRes.data)])
  )
    .map((y) => Number.parseInt(y, 10))
    .filter((y) => Number.isInteger(y))
    .sort((a, b) => a - b);

  return {
    holidays: holidaysRes.data,
    workdays: workdaysRes.data,
    solarHolidays: solarRes.data,
    lunarHolidays: lunarRes.data,
    weekHolidays: weekRes.data,
    minYear: allYears.length > 0 ? allYears[0] : null,
    maxYear: allYears.length > 0 ? allYears[allYears.length - 1] : null,
    allYears,
    loaded: holidaysRes.ok && workdaysRes.ok,
  };
}
