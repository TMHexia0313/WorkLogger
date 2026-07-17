using System.Globalization;
using System.Windows.Data;

namespace WorkLogger.Converters;

/// <summary>
/// null → false、非 null → true の変換 (Phase 3-B)。
/// </summary>
/// <remarks>
/// マスター・ディテールで「選択なし (null) なら編集フォームを無効化」に使う。
/// </remarks>
public class NullToBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is not null;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}