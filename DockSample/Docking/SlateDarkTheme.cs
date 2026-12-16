using System.Collections;
using System.Windows;
using System.Windows.Media;
using AvalonDock.Themes;

namespace DockSample.Docking;

/// <summary>
/// AvalonDock の VS2013 ダークを、少し青みのある色（VS の「クール スレート」風）にしたテーマ。
/// 使い方：<c>&lt;avalonDock:DockingManager.Theme&gt;&lt;docking:SlateDarkTheme /&gt;&lt;/avalonDock:DockingManager.Theme&gt;</c>
/// <para>
/// Vs2013DarkTheme の色（タブ・ペインの見出し・枠など 100 個以上）を1つずつ指定し直す代わりに、
/// 中の「暗い灰色」を全部 <see cref="Tint"/> で青みのある色に置き換える。
/// 文字の白や、強調の青（#007ACC）のような色の付いた色はそのまま。
/// </para>
/// <para>
/// アプリ側の色（Styles/Typography.xaml・Theme.xaml の暗い色、GraphView のグラフの色）も同じ計算で作ってあるので、
/// AvalonDock の部分とアプリの部分の色がそろう
/// </para>
/// </summary>
public sealed class SlateDarkTheme : DictionaryTheme
{
    public SlateDarkTheme()
        : base(CreateDictionary())
    {
    }

    /// <summary>
    /// 元の Vs2013DarkTheme の辞書を読み込み（MergedDictionaries）、置き換えた色だけを上書きした辞書を作る。
    /// ResourceDictionary は「自分の項目」が「読み込んだ辞書の項目」より優先されるので、元の辞書は書き換えずに済む
    /// </summary>
    private static ResourceDictionary CreateDictionary()
    {
        var source = new Vs2013DarkTheme().ThemeResourceDictionary;
        var result = new ResourceDictionary();
        result.MergedDictionaries.Add(source);

        foreach (var (key, value) in AllEntries(source))
        {
            switch (value)
            {
                case SolidColorBrush brush:
                    var tinted = Tint(brush.Color);
                    if (tinted == brush.Color) break;
                    var newBrush = new SolidColorBrush(tinted) { Opacity = brush.Opacity };
                    newBrush.Freeze();
                    result[key] = newBrush;
                    break;

                case Color color:
                    var tintedColor = Tint(color);
                    if (tintedColor != color) result[key] = tintedColor;
                    break;
            }
        }
        return result;
    }

    /// <summary>辞書の項目を全部（読み込んでいる辞書の中も）。後に出てきたものが優先されるよう、読み込んでいる辞書を先に返す</summary>
    private static IEnumerable<(object Key, object? Value)> AllEntries(ResourceDictionary dictionary)
    {
        foreach (var merged in dictionary.MergedDictionaries)
        {
            foreach (var entry in AllEntries(merged)) yield return entry;
        }
        foreach (DictionaryEntry entry in dictionary)
        {
            yield return (entry.Key, entry.Value);
        }
    }

    /// <summary>
    /// 暗い灰色（R・G・B がほぼ同じで、明るさが半分以下の色）を青みのある色にする。それ以外の色はそのまま返す。
    /// 赤を少し減らし、青を増やす。例：#2D2D30 → #292D3E、#1E1E1E → #1C1E2A。
    /// もっと青くしたい・控えめにしたいときは、ここの係数を変える（アプリ側の色も同じ式で作り直すとそろう）
    /// </summary>
    public static Color Tint(Color c)
    {
        var max = Math.Max(c.R, Math.Max(c.G, c.B));
        var min = Math.Min(c.R, Math.Min(c.G, c.B));
        if (max - min > 10 || max > 0x80) return c;

        static byte Clamp(double v) => (byte)Math.Clamp(Math.Round(v), 0, 255);
        return Color.FromArgb(c.A, Clamp(c.R * 0.92), Clamp(c.G * 0.98 + 1), Clamp(c.B * 1.12 + 8));
    }
}
