using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;

namespace Snow.Calendar.Desktop.Models;

/// <summary>
/// 设置窗口「副标题」标签页中的单条优先级项展示与交互模型。
/// </summary>
public sealed class SubtitleSettingRow : INotifyPropertyChanged
{
    private bool _isEnabled;
    private int _priority;
    private bool _canMoveUp;
    private bool _canMoveDown;
    private bool _isExpanded;
    private string? _customDescriptionOverride;

    public event PropertyChangedEventHandler? PropertyChanged;

    public SubtitleSettingRow(
        SubtitleKind kind,
        bool isEnabled,
        int priority,
        int totalCount,
        IEnumerable<HolidayOptionRow>? tierHolidays = null)
    {
        Kind = kind;
        (Title, Description) = GetMetadata(kind);
        _isEnabled = isEnabled;
        TierHolidays = new ObservableCollection<HolidayOptionRow>(tierHolidays ?? []);
        UpdateOrder(priority - 1, totalCount);
    }

    public SubtitleKind Kind { get; }

    public string Title { get; }

    public string Description { get; }

    public ObservableCollection<HolidayOptionRow> TierHolidays { get; }

    public bool IsHolidayTier => Kind is SubtitleKind.ImportantHoliday or SubtitleKind.NormalHoliday;

    public Visibility ExpandButtonVisibility => IsHolidayTier ? Visibility.Visible : Visibility.Collapsed;

    public string DescriptionText => _customDescriptionOverride ?? (IsHolidayTier
        ? $"{Description}（已选 {TierHolidays.Count} 项）"
        : Description);

    public string TierSummaryText => TierHolidays.Count > 0
        ? $"共 {TierHolidays.Count} 个节日，拖动或点击箭头调整同日冲突先后"
        : "当前档位暂无节日";

    public Visibility EmptyTierVisibility => IsHolidayTier && TierHolidays.Count == 0
        ? Visibility.Visible
        : Visibility.Collapsed;

    public Visibility NonEmptyTierVisibility => IsHolidayTier && TierHolidays.Count > 0
        ? Visibility.Visible
        : Visibility.Collapsed;

    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (_isExpanded == value)
            {
                return;
            }

            _isExpanded = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ExpandedVisibility));
            OnPropertyChanged(nameof(ExpandChevronGlyph));
            OnPropertyChanged(nameof(ExpandButtonText));
            OnPropertyChanged(nameof(ExpandButtonTooltip));
        }
    }

    public Visibility ExpandedVisibility => IsHolidayTier && IsExpanded ? Visibility.Visible : Visibility.Collapsed;

    public string ExpandChevronGlyph => IsExpanded ? "\uE70E" : "\uE70D";

    public string ExpandButtonText => IsExpanded ? "收起" : "展开";

    public string ExpandButtonTooltip => IsExpanded ? "收起档位内节日" : "展开档位内节日";

    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (_isEnabled == value)
            {
                return;
            }

            _isEnabled = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsChecked));
            OnPropertyChanged(nameof(ContentOpacity));
        }
    }

    public bool? IsChecked => IsEnabled;

    public double ContentOpacity => IsEnabled ? 1.0 : 0.52;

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

    public void ReplaceTierHolidays(IReadOnlyList<HolidayOptionRow> items)
    {
        TierHolidays.Clear();
        for (int i = 0; i < items.Count; i++)
        {
            items[i].UpdateOrder(i, items.Count);
            TierHolidays.Add(items[i]);
        }

        NotifyTierHolidaysChanged();
    }

    public void RefreshTierOrder()
    {
        for (int i = 0; i < TierHolidays.Count; i++)
        {
            TierHolidays[i].UpdateOrder(i, TierHolidays.Count);
        }

        NotifyTierHolidaysChanged();
    }

    public void NotifyTierHolidaysChanged()
    {
        OnPropertyChanged(nameof(DescriptionText));
        OnPropertyChanged(nameof(TierSummaryText));
        OnPropertyChanged(nameof(EmptyTierVisibility));
        OnPropertyChanged(nameof(NonEmptyTierVisibility));
    }

    public void UpdateCustomRuleSummary(int enabledCount, int totalCount)
    {
        _customDescriptionOverride = totalCount > 0
            ? $"{Description}（已启用 {enabledCount}/{totalCount}）"
            : $"{Description}（暂无规则）";
        OnPropertyChanged(nameof(DescriptionText));
    }

    private static (string Title, string Description) GetMetadata(SubtitleKind kind) => kind switch
    {
        SubtitleKind.CustomHoliday => ("自定义节日", "你专属的公历或农历节日"),
        SubtitleKind.ImportantHoliday => ("重要节日", "高优先混编节日，支持组内排序"),
        SubtitleKind.SolarTerm => ("二十四节气", "立春、清明、冬至等节气"),
        SubtitleKind.NormalHoliday => ("普通节日", "常规混编节日，支持组内排序"),
        _ => (kind.ToString(), string.Empty)
    };

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
