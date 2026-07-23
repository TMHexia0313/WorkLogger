using System;
using System.Globalization;
using System.Windows.Data;
using WorkLogger.Models;

namespace WorkLogger.Converters;

/// <summary>総計 MonthComparison → "当月 X h / 前月 Y h (差分 +Z h, 前月比 +N%)" 表示。</summary>
public class MonthComparisonToTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not MonthComparison m) return "";
        var ratio = m.IsNewThisMonth ? "新規"
                  : m.RatioPercent is { } r ? $"{r:+0.0;-0.0;0.0}%" : "—";
        return $"総稼働: 当月 {m.CurrentMinutes / 60.0:F1} h / 前月 {m.PreviousMinutes / 60.0:F1} h" +
               $"  (差分 {m.DiffHours:+0.0;-0.0;0.0} h, 前月比 {ratio})";
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}