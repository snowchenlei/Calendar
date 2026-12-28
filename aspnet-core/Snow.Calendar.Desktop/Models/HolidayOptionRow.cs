using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Snow.Calendar.Desktop.Models;

/// <summary>
/// 设置窗口「副标题」展开面板中的单个节日勾选行模型。
/// </summary>
public sealed class HolidayOptionRow : INotifyPropertyChanged
{
    private bool _isEnabled;

    public event PropertyChangedEventHandler? PropertyChanged;

    public HolidayOptionRow(
        SubtitleKind categoryKind,
        string name,
        string dateHint,
        bool defaultEnabled,
        bool isEnabled)
    {
        CategoryKind = categoryKind;
        Name = name;
        DateHint = dateHint;
        DefaultEnabled = defaultEnabled;
        _isEnabled = isEnabled;
    }

    public SubtitleKind CategoryKind { get; }

    public bool DefaultEnabled { get; }

    public string CategoryTitle => CategoryKind switch
    {
        SubtitleKind.LunarHoliday => "农历节日",
        SubtitleKind.SolarHoliday => "公历节日",
        SubtitleKind.WeekHoliday => "周次节日",
        _ => CategoryKind.ToString()
    };

    public string Name { get; }

    public string DateHint { get; }

    public string CategoryAndDateHint => string.IsNullOrEmpty(DateHint)
        ? CategoryTitle
        : $"{CategoryTitle} · {DateHint}";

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

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
