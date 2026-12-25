using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Snow.Calendar.Desktop.Models;

/// <summary>
/// 设置窗口「副标题」标签页中单条自定义节日规则的展示与交互模型。
/// </summary>
public sealed class CustomHolidayRuleRow : INotifyPropertyChanged
{
    private bool _isEnabled;

    public event PropertyChangedEventHandler? PropertyChanged;

    public CustomHolidayRuleRow(CustomHolidayRule rule)
    {
        Rule = rule.Clone();
        _isEnabled = Rule.Enabled;
    }

    public CustomHolidayRule Rule { get; }

    public string Id => Rule.Id;

    public string Name => Rule.Name;

    public string CalendarTypeLabel => Rule.CalendarTypeLabel;

    public string DateHint => Rule.DateHint;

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
            Rule.Enabled = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsChecked));
            OnPropertyChanged(nameof(ContentOpacity));
        }
    }

    public bool? IsChecked => IsEnabled;

    public double ContentOpacity => IsEnabled ? 1.0 : 0.52;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
