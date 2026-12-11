using Microsoft.UI.Xaml;

namespace Snow.Calendar.Desktop.Models;

public enum WeekStartDay
{
    Monday,
    Sunday
}

public enum AppThemeMode
{
    System,
    Light,
    Dark
}

/// <summary>
/// 桌面端用户偏好设置模型。
/// </summary>
public sealed class AppSettings
{
    public WeekStartDay FirstDayOfWeek { get; set; } = WeekStartDay.Monday;

    public bool ShowAdjacentMonthDays { get; set; } = true;

    public bool ShowWeekNumbers { get; set; }

    public AppThemeMode ThemeMode { get; set; } = AppThemeMode.System;

    public static AppSettings CreateDefault() => new();

    public AppSettings Clone() => new()
    {
        FirstDayOfWeek = FirstDayOfWeek,
        ShowAdjacentMonthDays = ShowAdjacentMonthDays,
        ShowWeekNumbers = ShowWeekNumbers,
        ThemeMode = ThemeMode
    };

    public bool ValueEquals(AppSettings? other) =>
        other is not null
        && FirstDayOfWeek == other.FirstDayOfWeek
        && ShowAdjacentMonthDays == other.ShowAdjacentMonthDays
        && ShowWeekNumbers == other.ShowWeekNumbers
        && ThemeMode == other.ThemeMode;

    public bool IsDefault() => ValueEquals(CreateDefault());

    public DayOfWeek ToSystemDayOfWeek() => FirstDayOfWeek switch
    {
        WeekStartDay.Sunday => DayOfWeek.Sunday,
        _ => DayOfWeek.Monday
    };

    public ElementTheme ToElementTheme() => ThemeMode switch
    {
        AppThemeMode.Light => ElementTheme.Light,
        AppThemeMode.Dark => ElementTheme.Dark,
        _ => ElementTheme.Default
    };
}
