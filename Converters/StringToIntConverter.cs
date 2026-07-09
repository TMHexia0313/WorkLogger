using System.Globalization;
using System.Windows.Data;

namespace WorkLogger.Converters;

/// <summary>
/// string ⇄ int の双方向変換 (Phase 3-A)。
/// </summary>
/// <remarks>
/// <para>
/// TextBox に int を Binding する際、空文字や不正値で ConvertBack が
/// FormatException を投げる問題を解決する。
/// </para>
/// <para>
/// Phase 2.3-8 の教訓「Converter の適材適所」:
/// - 値 1 個の変換 (string ⇄ int) = Converter に最適
/// - 空文字時は Binding.DoNothing で変換をスキップ (例外回避)
/// </para>
/// </remarks>
public class StringToIntConverter : IValueConverter
{
    /// <summary>int → string (表示時)。</summary>
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value?.ToString() ?? "";
    }

    /// <summary>string → int (入力時)。空文字/不正値は変換スキップ。</summary>
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var text = value as string;

        // 空文字や null は変換せず、ViewModel の値を維持 (例外回避)
        if (string.IsNullOrEmpty(text))
        {
            return Binding.DoNothing;
        }

        // int 変換を試みる
        if (int.TryParse(text, out var result))
        {
            return result;
        }

        // 不正値も変換せず維持
        return Binding.DoNothing;
    }
}