using System.ComponentModel;
using System.Reflection;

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
