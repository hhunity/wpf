using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Windows.Data;

namespace DockSample.Converters;

/// <summary>
/// enum の値を、その値に付けた [Description("…")] の文字列にする（付いていなければ名前のまま）。
/// 画面に出す名前を enum の名前と分けるため。JSON には名前で保存されるので、Description を変えても前の設定はそのまま読める。
/// ComboBox ごとに書かなくて済むよう、App.xaml で enum の型ごとの DataTemplate に1回だけ使う
/// </summary>
public class EnumDescriptionConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not Enum e) return value;
        var field = e.GetType().GetField(e.ToString());
        return field?.GetCustomAttribute<DescriptionAttribute>()?.Description ?? e.ToString();
    }

    // 表示にしか使わないので、戻す向きは使わない
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}
