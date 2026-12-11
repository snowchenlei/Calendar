using Microsoft.UI.Xaml;

namespace Snow.Calendar.Desktop.Models;

/// <summary>
/// 月历星期表头单列模型。
/// </summary>
public sealed class WeekdayHeaderItem
{
    public required string Label { get; init; }

    public required bool IsWeekend { get; init; }

    public Visibility WeekdayVisibility => IsWeekend ? Visibility.Collapsed : Visibility.Visible;

    public Visibility WeekendVisibility => IsWeekend ? Visibility.Visible : Visibility.Collapsed;
}
