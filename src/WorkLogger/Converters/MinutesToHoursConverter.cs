using System;
using System.Globalization;
using System.Windows.Data;

namespace WorkLogger.Converters;

/// <summary>分(double) → "F1 h" 表記。</summary>
public class MinutesToHoursConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is double min ? $"{min / 60.0:F1} h" : "0.0 h";
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}