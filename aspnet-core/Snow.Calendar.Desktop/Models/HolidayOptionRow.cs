using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Snow.Calendar.Desktop.Models;

/// <summary>
/// 设置窗口「副标题」档位展开列表中的单条节日排序行模型。
/// </summary>
public sealed class HolidayOptionRow : INotifyPropertyChanged
{
    private int _priority;
    private bool _canMoveUp;
    private bool _canMoveDown;

    public event PropertyChangedEventHandler? PropertyChanged;

    public HolidayOptionRow(
        SubtitleKind tierKind,
        string name,
        string dateHint,
        string filterTagLabel,
        int index,
        int totalCount)
    {
        TierKind = tierKind;
        Name = name;
        DateHint = dateHint;
        FilterTagLabel = filterTagLabel;
        UpdateOrder(index, totalCount);
    }

    public SubtitleKind TierKind { get; }

    public string Name { get; }

    public string DateHint { get; }

    public string FilterTagLabel { get; }

    public string MetaHint => string.IsNullOrEmpty(DateHint)
        ? FilterTagLabel
        : string.IsNullOrEmpty(FilterTagLabel)
            ? DateHint
            : $"{FilterTagLabel} · {DateHint}";

    public string SwitchTierLabel => TierKind == SubtitleKind.ImportantHoliday ? "降为普通" : "设为重要";

    public string SwitchTierTooltip => TierKind == SubtitleKind.ImportantHoliday
        ? "移入「普通节日」档位"
        : "提升到「重要节日」档位";

    public int Priority
    {
        get => _priority;
        private set
        {
            if (_priority == value)
            {
                return;
            }

            _priority = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(PriorityText));
        }
    }

    public string PriorityText => Priority.ToString();

    public bool CanMoveUp
    {
        get => _canMoveUp;
        private set
        {
            if (_canMoveUp == value)
            {
                return;
            }

            _canMoveUp = value;
            OnPropertyChanged();
        }
    }

    public bool CanMoveDown
    {
        get => _canMoveDown;
        private set
        {
            if (_canMoveDown == value)
            {
                return;
            }

            _canMoveDown = value;
            OnPropertyChanged();
        }
    }

    public void UpdateOrder(int index, int totalCount)
    {
        Priority = index + 1;
        CanMoveUp = index > 0;
        CanMoveDown = index >= 0 && index < totalCount - 1;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
