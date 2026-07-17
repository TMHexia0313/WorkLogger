using System.Globalization;
using System.Windows.Data;

namespace WorkLogger.Converters;

/// <summary>
/// bool を反転する (true → false, false → true) 変換 (v1.3.0)。
/// </summary>
/// <remarks>
/// 「処理中 (IsBusy=true) はボタンを無効化 (IsEnabled=false)」等に使う。
/// </remarks>
public class InverseBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is bool b ? !b : true;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => value is bool b ? !b : false;
}