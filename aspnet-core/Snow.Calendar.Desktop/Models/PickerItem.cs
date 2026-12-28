using Microsoft.UI.Xaml;

namespace Snow.Calendar.Desktop.Models;

/// <summary>
/// 年月快速选择器中的单个年份或月份选项。
/// </summary>
public sealed class PickerItem
{
    public required int Value { get; init; }

    public required string Label { get; init; }

    public required bool IsHighlighted { get; init; }

    public Visibility HighlightVisibility =>
        IsHighlighted ? Visibility.Visible : Visibility.Collapsed;

    public Visibility NormalTextVisibility =>
        !IsHighlighted ? Visibility.Visible : Visibility.Collapsed;
}
