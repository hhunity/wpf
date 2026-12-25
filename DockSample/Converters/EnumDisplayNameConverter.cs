using System.Globalization;
using System.Windows.Data;
using DockSample.Settings;

namespace DockSample.Converters;

/// <summary>
/// enum の値を、画面に出す名前にする（[Display] の Name、なければ名前のまま。EnumExtensions.GetDisplayName）。
/// ConverterParameter に用途の名前（EnumTextKind。Short、Menu など）を書くと、その用途の名前にする（[EnumText]、Short なら [Display] の ShortName）。
/// 画面に出す名前を enum の名前と分けるため。JSON には名前で保存されるので、[Display] を変えても前の設定はそのまま読める。
/// ComboBox ごとに書かなくて済むよう、App.xaml で enum の型ごとの DataTemplate に1回だけ使う
/// </summary>
public class EnumDisplayNameConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is Enum e ? e.GetDisplayName(parameter as string) : value;

    // 表示にしか使わないので、戻す向きは使わない
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}
