using System.Globalization;
using System.Windows.Data;
using DockSample.Settings;

namespace DockSample.Converters;

/// <summary>
/// enum の値を、その値に付けた [Description("…")] の文字列にする（付いていなければ名前のまま）。
/// 画面に出す名前を enum の名前と分けるため。JSON には名前で保存されるので、Description を変えても前の設定はそのまま読める。
/// ComboBox ごとに書かなくて済むよう、App.xaml で enum の型ごとの DataTemplate に1回だけ使う
/// </summary>
public class EnumDescriptionConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is Enum e ? e.GetDescription() : value;

    // 表示にしか使わないので、戻す向きは使わない
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}
