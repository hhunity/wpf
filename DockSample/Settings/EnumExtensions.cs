using System.ComponentModel;
using System.Reflection;
using System.Text.Json;

namespace DockSample.Settings;

/// <summary>enum の共通の操作</summary>
public static class EnumExtensions
{
    /// <summary>
    /// 値に付けた [Description("…")] の文字列（付いていなければ名前）。画面に出す名前を enum の名前と分けるため。
    /// XAML からは Converters/EnumDescriptionConverter を通して使う
    /// </summary>
    public static string GetDescription(this Enum value) =>
        value.GetType().GetField(value.ToString())?.GetCustomAttribute<DescriptionAttribute>()?.Description
        ?? value.ToString();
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
