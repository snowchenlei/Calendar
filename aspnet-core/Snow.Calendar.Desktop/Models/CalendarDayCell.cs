using System.ComponentModel;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Snow.Calendar.Common.Model;

namespace Snow.Calendar.Desktop.Models;

/// <summary>
/// 7×6 月历网格中的单个日期单元模型。
/// </summary>
public sealed class CalendarDayCell : INotifyPropertyChanged
{
    private bool _isSelected;

    public event PropertyChangedEventHandler? PropertyChanged;

    public required DateTime Date { get; init; }

    public required int DayNumber { get; init; }

    public required string SubtitleText { get; init; }

    public required bool IsSpecialSubtitle { get; init; }

    public required bool IsCurrentMonth { get; init; }

    public required bool IsToday { get; init; }

    public required bool IsWeekend { get; init; }

    public required DayType DayType { get; init; }

    public bool ShowRestBadge { get; init; }

    public bool ShowWorkBadge { get; init; }

    /// <summary>
    /// 隐藏非本月补齐日期时，首末行内的非本月空位标记为不可交互占位格。
    /// </summary>
    public bool IsPlaceholder { get; init; }

    public bool IsInteractive => !IsPlaceholder;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value)
            {
                return;
            }

            _isSelected = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SelectedBorderVisibility));
            OnPropertyChanged(nameof(TodaySelectedBorderVisibility));
        }
    }

    public double CellOpacity => IsPlaceholder ? 0.0 : (IsCurrentMonth ? 1.0 : 0.42);

    /// <summary>
    /// 放假日或周末设置显示「休」、调休补班日显示「班」，其余日期无角标。
    /// </summary>
    public string BadgeText => ShowRestBadge
        ? "休"
        : (ShowWorkBadge ? "班" : string.Empty);

    /// <summary>
    /// 周末常规双休日及法定放假日按休息日标红；调休补班日按工作日色显示。
    /// </summary>
    public bool IsRestDay => DayType is DayType.Weekend or DayType.Holiday;

    public Visibility TodayBackgroundVisibility =>
        IsToday ? Visibility.Visible : Visibility.Collapsed;

    public Visibility HolidayCellBackgroundVisibility =>
        !IsToday && DayType == DayType.Holiday ? Visibility.Visible : Visibility.Collapsed;

    public Visibility WorkCellBackgroundVisibility =>
        !IsToday && DayType == DayType.CompensationWork ? Visibility.Visible : Visibility.Collapsed;

    public Visibility SelectedBorderVisibility =>
        IsSelected && !IsToday ? Visibility.Visible : Visibility.Collapsed;

    public Visibility TodaySelectedBorderVisibility =>
        IsSelected && IsToday ? Visibility.Visible : Visibility.Collapsed;

    public Visibility NormalWorkdayTextVisibility =>
        !IsToday && !IsRestDay ? Visibility.Visible : Visibility.Collapsed;

    public Visibility NormalRestDayTextVisibility =>
        !IsToday && IsRestDay ? Visibility.Visible : Visibility.Collapsed;

    public Visibility TodayTextVisibility =>
        IsToday ? Visibility.Visible : Visibility.Collapsed;

    public bool HasSubtitle => !string.IsNullOrWhiteSpace(SubtitleText);

    public Visibility SubtitleContainerVisibility =>
        HasSubtitle ? Visibility.Visible : Visibility.Collapsed;

    public Visibility NormalPlainSubtitleVisibility =>
        !IsToday && !IsSpecialSubtitle ? Visibility.Visible : Visibility.Collapsed;

    public Visibility NormalSpecialSubtitleVisibility =>
        !IsToday && IsSpecialSubtitle ? Visibility.Visible : Visibility.Collapsed;

    public Visibility NormalHolidayBadgeVisibility =>
        !IsToday && ShowRestBadge ? Visibility.Visible : Visibility.Collapsed;

    public Visibility NormalWorkBadgeVisibility =>
        !IsToday && ShowWorkBadge ? Visibility.Visible : Visibility.Collapsed;

    public Visibility TodayBadgeVisibility =>
        IsToday && (ShowRestBadge || ShowWorkBadge)
            ? Visibility.Visible
            : Visibility.Collapsed;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
