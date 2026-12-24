using System.Globalization;
using System.Windows.Data;
using DockSample.Settings;

namespace DockSample.Converters;

/// <summary>
/// enum の値を、画面に出す名前にする（[Display] の Name、なければ [Description]、どちらもなければ名前のまま。EnumExtensions.GetDisplayName）。
/// ConverterParameter=Short なら短い名前（[Display] の ShortName）にする。一覧など、場所によって短くしたいとき用。
/// 画面に出す名前を enum の名前と分けるため。JSON には名前で保存されるので、Description を変えても前の設定はそのまま読める。
/// ComboBox ごとに書かなくて済むよう、App.xaml で enum の型ごとの DataTemplate に1回だけ使う
/// </summary>
public class EnumDescriptionConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is Enum e ? e.GetDisplayName(shortName: parameter as string == "Short") : value;

    // 表示にしか使わないので、戻す向きは使わない
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}
