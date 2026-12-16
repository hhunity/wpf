using System.Windows;
using DockSample.Settings;

namespace DockSample.Services;

/// <summary>見た目（リソース）を実行中に変更するサービス</summary>
public interface IAppearanceService
{
    /// <summary>本文の文字サイズを変更する。見出しなどもそれに合わせて拡縮する</summary>
    void ApplyBaseFontSize(double size);

    /// <summary>今の色のテーマ</summary>
    AppTheme CurrentTheme { get; }

    /// <summary>色のテーマを切り替える。画面はその場で塗り直される</summary>
    void ApplyTheme(AppTheme theme);

    /// <summary>
    /// テーマが変わった。DynamicResource では塗り直せない部分（AvalonDock のテーマ）が受け取って自分で切り替える。
    /// （グラフは色の辞書を直接見ているので、これを使わなくても塗り直される）
    /// </summary>
    event EventHandler? ThemeChanged;
}

/// <summary>
/// App.xaml のリソースを差し替える。
/// ・文字サイズ：Styles/Typography.xaml の FontSize.* を差し替える
/// ・テーマ：App.xaml の MergedDictionaries の1つ目にある色の辞書（Styles/Colors/～.xaml）を、別のテーマのものに差し替える
/// どちらもスタイル側が DynamicResource で参照しているので、差し替えると画面に即反映される（VS のテーマ切り替えと同じ仕組み）。
/// （ViewModel から Application.Current を直接触らないよう、サービスに分けている）
/// </summary>
public class AppearanceService : IAppearanceService
{
    /// <summary>色の辞書のフォルダ。App.xaml の MergedDictionaries からこれを含むものを探して差し替える</summary>
    private const string ColorsFolder = "Styles/Colors/";

    /// <summary>App.xaml で最初に読み込んでいる色（Styles/Colors/Slate.xaml）</summary>
    public AppTheme CurrentTheme { get; private set; } = AppTheme.Slate;

    public event EventHandler? ThemeChanged;

    public void ApplyBaseFontSize(double size)
    {
        var resources = Application.Current.Resources;
        resources["FontSize.Caption"] = size - 1;
        resources["FontSize.Body"]    = size;
        resources["FontSize.Heading"] = size + 2;
        resources["FontSize.Title"]   = size + 6;
    }

    public void ApplyTheme(AppTheme theme)
    {
        // JSON を手で書き換えて存在しない値（数字など）が入っていたら、今のテーマのままにする
        if (theme == CurrentTheme || !Enum.IsDefined(theme)) return;

        var merged = Application.Current.Resources.MergedDictionaries;
        var colors = new ResourceDictionary
        {
            Source = new Uri($"/DockSample;component/{ColorsFolder}{theme}.xaml", UriKind.Relative),
        };

        // 今の色の辞書と入れ替える（同じ位置に入れる。見つからなければ先頭に足す）
        var index = merged.ToList().FindIndex(d => d.Source?.OriginalString.Contains(ColorsFolder) == true);
        if (index >= 0) merged[index] = colors;
        else merged.Insert(0, colors);

        CurrentTheme = theme;
        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }
}
