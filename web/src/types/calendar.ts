export type ScheduleMap = Record<string, Record<string, number[]>>;

export interface SolarOrLunarHolidayRule {
  Month: number;
  Day: number;
  Recess: number;
  HolidayName: string;
  ShortName?: string;
  HolidayAll: string;
  DefaultEnabled: boolean;
}

export interface WeekHolidayRule {
  Month: number;
  WeekAtMonth: number;
  WeekDay: number;
  HolidayName: string;
  ShortName?: string;
  DefaultEnabled: boolean;
}

export interface CalendarConfigs {
  holidays: ScheduleMap;
  workdays: ScheduleMap;
  solarHolidays: SolarOrLunarHolidayRule[];
  lunarHolidays: SolarOrLunarHolidayRule[];
  weekHolidays: WeekHolidayRule[];
  minYear: number | null;
  maxYear: number | null;
  allYears: number[];
  loaded: boolean;
}

export type DayScheduleKind = "holiday" | "workday" | "weekend" | "normal";

export interface DayScheduleInfo {
  kind: DayScheduleKind;
  label: string;
  tag: "" | "休" | "班";
}

export interface CalendarCellData {
  key: string;
  date: Date;
  year: number;
  month: number;
  day: number;
  inCurrentMonth: boolean;
  isToday: boolean;
  isWeekend: boolean;
  schedule: DayScheduleInfo;
  /** 格子副标题（优先级：主要文化节日 > 二十四节气 > 农历初一月份/日期） */
  subtitle: string;
  subtitleKind: "holiday" | "term" | "lunar";
  lunarShort: string;
  solarTerm: string;
  primaryHoliday: string;
}

export interface DayDetailInfo {
  date: Date;
  year: number;
  month: number;
  day: number;
  isBigSolarMonth: boolean;
  weekdayText: string;
  solarDateText: string;
  solarHeaderText: string;
  lunarFullText: string;
  lunarShortText: string;
  lunarMonthDayText: string;
  ganZhiText: string;
  yearSexagenary: string;
  monthSexagenary: string;
  daySexagenary: string;
  animal: string;
  yearNaYin: string;
  monthNaYin: string;
  dayNaYin: string;
  solarConstellation: string;
  solarBirthStone: string;
  solarPalace: string;
  solarPlanet: string;
  twentyEightStar: string;
  solarTerm: string;
  solarTermProgress: string;
  holidays: string[];
  allHolidays: string[];
  schedule: DayScheduleInfo;
  offsetFromToday: number;
  offsetFromTodayText: string;
}

export interface HolidayJumpOption {
  id: string;
  label: string;
  date: Date;
}

export interface ReleaseAssetInfo {
  name: string;
  url: string;
  sizeText: string;
}

export interface LatestReleaseInfo {
  tagName: string;
  htmlUrl: string;
  installer: ReleaseAssetInfo | null;
  portable: ReleaseAssetInfo | null;
}
