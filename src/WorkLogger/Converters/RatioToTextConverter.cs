using System;
using System.Globalization;
using System.Windows.Data;
using WorkLogger.Models;

namespace WorkLogger.Converters;

/// <summary>MonthComparison → 前月比の表示文字列 (新規/消滅/%)。</summary>
public class RatioToTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not MonthComparison m) return "";
        if (m.IsNewThisMonth) return "新規";
        if (m.IsGoneThisMonth) return "-100% (消滅)";
        return m.RatioPercent is { } r ? $"{r:+0.0;-0.0;0.0}%" : "—";
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}