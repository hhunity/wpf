using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text.Json;

namespace DockSample.Settings;

/// <summary>enum の共通の操作</summary>
public static class EnumExtensions
{
    /// <summary>
    /// 画面に出す名前。enum の名前（JSON に保存する名前）とは分けて、自由に変えられるようにするため。
    /// kind で用途を選ぶ（EnumTextKind の定数。null ならふつうの名前）。探す順：
    ///   1. その用途の [EnumText(kind, "…")]
    ///   2. kind が Short なら [Display] の ShortName
    ///   3. [Display] の Name
    ///   4. [Description]（自分で属性を付け直せない enum、ほかのライブラリのもののため。自分の enum は [Display] にそろえる）
    ///   5. enum の名前
    /// XAML からは Converters/EnumDisplayNameConverter を通して使う（ConverterParameter=用途の名前）
    /// </summary>
    public static string GetDisplayName(this Enum value, string? kind = null)
    {
        var field = value.GetType().GetField(value.ToString());
        if (field is null) return value.ToString();   // フラグの組み合わせなど、名前のない値

        if (kind is not null
            && field.GetCustomAttributes<EnumTextAttribute>().FirstOrDefault(t => t.Kind == kind) is { } text)
        {
            return text.Text;
        }

        var display = field.GetCustomAttribute<DisplayAttribute>();
        // GetShortName は、ShortName がなければ Name を返す
        var name = kind == EnumTextKind.Short ? display?.GetShortName() : display?.GetName();
        return name
            ?? field.GetCustomAttribute<DescriptionAttribute>()?.Description
            ?? value.ToString();
    }
}

/// <summary>
/// 自作の JSON コンバータで、辞書のキー（文字列）を enum にする。
/// （コンバータを書かない辞書なら、System.Text.Json が enum のキーをそのまま読み書きするので、これは要らない）
/// </summary>
public static class EnumKey
{
    /// <summary>
    /// キーの文字列を enum にする。知らない名前はエラー
    /// （捨てると、次の保存でそのデータが消えてしまうため。設定ファイルなら .bak を読むか、読み込み失敗のダイアログになる）。
    /// 大文字小文字の違いと、数字（"0"。Enum.TryParse は値として読めてしまう）もエラーにして、名前だけを受け付ける
    /// </summary>
    public static TEnum Parse<TEnum>(string name) where TEnum : struct, Enum =>
        name.Length > 0 && !char.IsAsciiDigit(name[0]) && name[0] != '-'
        && Enum.TryParse<TEnum>(name, ignoreCase: false, out var value) && Enum.IsDefined(value)
            ? value
            : throw new JsonException(
                $"Unknown {typeof(TEnum).Name} \"{name}\". Expected one of: {string.Join(", ", Enum.GetNames<TEnum>())}.");
}
