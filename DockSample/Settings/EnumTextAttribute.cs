namespace DockSample.Settings;

/// <summary>
/// enum の値に、用途ごとの画面の名前を付ける（[Display] の Name・ShortName だけでは足りないとき）。
///   [Display(Name = "Pulse Generator", ShortName = "PG")]
///   [EnumText(EnumTextKind.Menu, "New pulse generator waveform")]
///   PulseGen,
/// 読むのは EnumExtensions.GetDisplayName(kind)、XAML では ConverterParameter=用途の名前。
/// その用途の名前を付けていない値は、[Display] の Name になる（全部の値に付けなくてよい）
/// </summary>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = true)]
public sealed class EnumTextAttribute(string kind, string text) : Attribute
{
    /// <summary>用途の名前（EnumTextKind の定数を使う）</summary>
    public string Kind { get; } = kind;

    /// <summary>その用途で出す文字</summary>
    public string Text { get; } = text;
}

/// <summary>
/// 用途の名前の一覧。XAML の ConverterParameter にも同じ文字を書く。
/// 文字列を直接書くと打ち間違えても気付かないので、コードではここの定数を使う。用途を増やしたらここに足す
/// </summary>
public static class EnumTextKind
{
    /// <summary>短い名前（一覧など狭いところ）。EnumText がなければ [Display] の ShortName</summary>
    public const string Short = "Short";

    /// <summary>メニューや「追加 ▾」の項目に出す名前</summary>
    public const string Menu = "Menu";
}
