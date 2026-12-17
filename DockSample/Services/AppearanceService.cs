using System.Windows;
using DockSample.Settings;

namespace DockSample.Services;

/// <summary>見た目（リソース）を実行中に変更するサービス</summary>
public interface IAppearanceService
{
    /// <summary>
    /// 起動時に1回だけ呼ぶ：スタイル（色・文字・コントロールの見た目）を App のリソースに読み込む。
    /// 画面（ウィンドウ・ペイン）を作るより前に呼ぶこと
    /// </summary>
    void LoadStyles(AppTheme theme);

    /// <summary>本文の文字サイズを変更する。見出しなどもそれに合わせて拡縮する</summary>
    void ApplyBaseFontSize(double size);

    /// <summary>今画面に出ている色のテーマ</summary>
    AppTheme CurrentTheme { get; }

    /// <summary>
    /// このテーマにするには再起動が要るか。
    /// 「標準」とほかのテーマの間の切り替えは、コントロールの見た目（Styles/Theme.xaml）を読み込むかどうかが変わるので、その場ではできない
    /// </summary>
    bool NeedsRestart(AppTheme theme);

    /// <summary>色のテーマを切り替える。画面はその場で塗り直される（再起動が要るテーマなら何もしない）</summary>
    void ApplyTheme(AppTheme theme);

    /// <summary>
    /// テーマが変わった。DynamicResource では塗り直せない部分（AvalonDock のテーマ）が受け取って自分で切り替える。
    /// （グラフは色の辞書を直接見ているので、これを使わなくても塗り直される）
    /// </summary>
    event EventHandler? ThemeChanged;
}

/// <summary>
/// App のリソースを読み込む・差し替える。
/// ・起動時（LoadStyles）：App.xaml で読み込んである既定（色 → 文字 → コントロールの見た目（Theme.xaml）→ コントロールのスタイル（Controls.xaml））を、
///   設定のテーマに合わせて入れ替える。「標準」のときは Theme.xaml を外すので、WPF のデフォルトの見た目になる。
///   Controls.xaml の x:Key 付きスタイルは BasedOn="{StaticResource {x:Type TextBox}}" で、そのとき読み込まれている見た目を引き継ぐ
///   （Theme.xaml がなければ WPF のデフォルトのスタイル）。なので順番が大事で、ここで1回だけ決める
/// ・文字サイズ：Styles/Typography.xaml の FontSize.* を差し替える
/// ・テーマ：色の辞書（Styles/Colors/～.xaml）を、別のテーマのものに差し替える
/// どちらもスタイル側が DynamicResource で参照しているので、差し替えると画面に即反映される（VS のテーマ切り替えと同じ仕組み）。
/// （ViewModel から Application.Current を直接触らないよう、サービスに分けている）
/// </summary>
public class AppearanceService : IAppearanceService
{
    /// <summary>色の辞書のフォルダ。App のリソースからこれを含むものを探して差し替える</summary>
    private const string ColorsFolder = "Styles/Colors/";

    /// <summary>起動時に Theme.xaml（作り直した見た目）を読み込まなかった（＝「標準」で起動した）</summary>
    private bool _standardControls;

    public AppTheme CurrentTheme { get; private set; } = AppTheme.Slate;

    public event EventHandler? ThemeChanged;

    public void LoadStyles(AppTheme theme)
    {
        // JSON を手で書き換えて存在しない値（数字など）が入っていたら、既定のテーマにする
        if (!Enum.IsDefined(theme)) theme = AppTheme.Slate;

        // App.xaml では既定（スレートの色＋Theme.xaml＋Controls.xaml）を読み込んである
        var merged = Application.Current.Resources.MergedDictionaries;

        // 「標準」なら Theme.xaml（作り直した見た目）を外す
        _standardControls = theme == AppTheme.Standard;
        if (_standardControls)
        {
            var themeIndex = IndexOf(merged, "Styles/Theme.xaml");
            if (themeIndex >= 0) merged.RemoveAt(themeIndex);
        }

        // Controls.xaml は、どのテーマでも必ずここで読み直す。
        // App.xaml の読み込み中は、Controls.xaml の BasedOn="{StaticResource {x:Type Button}}" から
        // 隣の Theme.xaml が見えず、WPF のデフォルトのスタイルを引き継いでしまう（Button.Default などが標準の見た目になる）。
        // App のリソースがそろった今読み直すと、Theme.xaml の見た目（「標準」なら WPF のデフォルト）を正しく引き継ぐ
        var controlsIndex = IndexOf(merged, "Styles/Controls.xaml");
        if (controlsIndex >= 0) merged[controlsIndex] = Load("Styles/Controls.xaml");
        else merged.Add(Load("Styles/Controls.xaml"));

        ReplaceColors(theme);
        CurrentTheme = theme;
    }

    public void ApplyBaseFontSize(double size)
    {
        var resources = Application.Current.Resources;
        resources["FontSize.Caption"] = size - 1;
        resources["FontSize.Body"]    = size;
        resources["FontSize.Heading"] = size + 2;
        resources["FontSize.Title"]   = size + 6;
    }

    public bool NeedsRestart(AppTheme theme) => (theme == AppTheme.Standard) != _standardControls;

    public void ApplyTheme(AppTheme theme)
    {
        if (theme == CurrentTheme || !Enum.IsDefined(theme) || NeedsRestart(theme)) return;

        ReplaceColors(theme);
        CurrentTheme = theme;
        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>今の色の辞書を、このテーマのものと入れ替える（同じ位置に入れる。見つからなければ先頭に足す）</summary>
    private static void ReplaceColors(AppTheme theme)
    {
        var merged = Application.Current.Resources.MergedDictionaries;
        var colors = Load(ColorsFolder + $"{theme}.xaml");
        var index = merged.ToList().FindIndex(d => d.Source?.OriginalString.Contains(ColorsFolder) == true);
        if (index >= 0) merged[index] = colors;
        else merged.Insert(0, colors);
    }

    /// <summary>App のリソースの中で、このファイル（Styles/Theme.xaml など）を読み込んでいる辞書の位置。なければ -1</summary>
    private static int IndexOf(IList<ResourceDictionary> merged, string path) =>
        merged.ToList().FindIndex(d => d.Source?.OriginalString.EndsWith(path, StringComparison.OrdinalIgnoreCase) == true);

    /// <summary>このアプリのアセンブリ名（プロジェクト名と違っても動くよう、実行中のものから取る）</summary>
    private static readonly string AssemblyName = typeof(AppearanceService).Assembly.GetName().Name!;

    /// <summary>
    /// このプロジェクトの XAML のリソース辞書を読み込む（path はプロジェクトのフォルダからの位置。例：Styles/Typography.xaml）。
    /// 見つからないとここで例外になるので、ファイル名・フォルダ名と、ビルドアクションが「Page」になっているかを確認すること
    /// </summary>
    private static ResourceDictionary Load(string path) =>
        new() { Source = new Uri($"pack://application:,,,/{AssemblyName};component/{path}", UriKind.Absolute) };
}
