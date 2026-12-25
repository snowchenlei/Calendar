using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;

namespace Snow.Calendar.Desktop.Models;

/// <summary>
/// 设置窗口「副标题」标签页中的单条配置展示与交互模型。
/// </summary>
public sealed class SubtitleSettingRow : INotifyPropertyChanged
{
    private bool _isEnabled;
    private int _priority;
    private bool _canMoveUp;
    private bool _canMoveDown;
    private bool _isExpanded;
    private string _searchText = string.Empty;
    private string? _customDescriptionOverride;

    public event PropertyChangedEventHandler? PropertyChanged;

    public SubtitleSettingRow(
        SubtitleKind kind,
        bool isEnabled,
        int priority,
        int totalCount,
        IReadOnlyList<HolidayOptionRow>? holidayOptions = null)
    {
        Kind = kind;
        (Title, Description) = GetMetadata(kind);
        _isEnabled = isEnabled;
        AllHolidayOptions = holidayOptions ?? [];
        FilteredHolidayOptions = new ObservableCollection<HolidayOptionRow>(AllHolidayOptions);
        UpdateOrder(priority - 1, totalCount);
    }

    public SubtitleKind Kind { get; }

    public string Title { get; }

    public string Description { get; }

    public IReadOnlyList<HolidayOptionRow> AllHolidayOptions { get; }

    public ObservableCollection<HolidayOptionRow> FilteredHolidayOptions { get; }

    public bool HasHolidayOptions => AllHolidayOptions.Count > 0;

    public Visibility ExpandButtonVisibility => HasHolidayOptions ? Visibility.Visible : Visibility.Collapsed;

    public Visibility SearchBoxVisibility => AllHolidayOptions.Count > 12 ? Visibility.Visible : Visibility.Collapsed;

    public int EnabledHolidayCount => AllHolidayOptions.Count(item => item.IsEnabled);

    public string DescriptionText => _customDescriptionOverride ?? (HasHolidayOptions
        ? $"{Description}（已选 {EnabledHolidayCount}/{AllHolidayOptions.Count}）"
        : Description);

    public string HolidaySummaryText => $"已启用 {EnabledHolidayCount} / {AllHolidayOptions.Count} 项";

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
        }
    }

    public Visibility ExpandedVisibility => HasHolidayOptions && IsExpanded ? Visibility.Visible : Visibility.Collapsed;

    public string ExpandChevronGlyph => IsExpanded ? "\uE70E" : "\uE70D";

    public string SearchText
    {
        get => _searchText;
        set
        {
            string next = value ?? string.Empty;
            if (string.Equals(_searchText, next, StringComparison.Ordinal))
            {
                return;
            }

            _searchText = next;
            OnPropertyChanged();
            ApplyHolidayFilter();
        }
    }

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

    public void NotifyHolidaySelectionChanged()
    {
        OnPropertyChanged(nameof(EnabledHolidayCount));
        OnPropertyChanged(nameof(DescriptionText));
        OnPropertyChanged(nameof(HolidaySummaryText));
    }

    public void UpdateCustomRuleSummary(int enabledCount, int totalCount)
    {
        _customDescriptionOverride = totalCount > 0
            ? $"{Description}（已启用 {enabledCount}/{totalCount}）"
            : $"{Description}（暂无规则）";
        OnPropertyChanged(nameof(DescriptionText));
    }

    private void ApplyHolidayFilter()
    {
        string keyword = _searchText.Trim();
        IEnumerable<HolidayOptionRow> matches = string.IsNullOrEmpty(keyword)
            ? AllHolidayOptions
            : AllHolidayOptions.Where(item =>
                item.Name.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                || item.DateHint.Contains(keyword, StringComparison.OrdinalIgnoreCase));

        FilteredHolidayOptions.Clear();
        foreach (HolidayOptionRow item in matches)
        {
            FilteredHolidayOptions.Add(item);
        }
    }

    private static (string Title, string Description) GetMetadata(SubtitleKind kind) => kind switch
    {
        SubtitleKind.CustomHoliday => ("自定义节日", "用户本地添加的公历或农历规则"),
        SubtitleKind.SolarTerm => ("二十四节气", "立春、清明、冬至等节气"),
        SubtitleKind.LunarHoliday => ("农历节日", "春节、元宵节、端午节、中秋节等"),
        SubtitleKind.SolarHoliday => ("公历节日", "元旦、劳动节、国庆节及纪念日"),
        SubtitleKind.WeekHoliday => ("周次节日", "母亲节、父亲节、感恩节等"),
        SubtitleKind.LunarDate => ("农历日期", "常规农历日，初一显示农历月份"),
        _ => (kind.ToString(), string.Empty)
    };

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
