using System.ComponentModel;

namespace DockSample.Settings;

/// <summary>
/// 保存する設定（ただのデータ）。設定フォルダの中に、セクションごとのファイルとして保存される
/// （General → general.json、Appearance → appearance.json、Items → items.json、ItemFilters → item-filters.json、Waveforms → waveforms.json、
/// DeviceSettings → device-settings.json、Channels → channels.json。対応は JsonSettingsService.Sections）。
/// ・ここに書いた初期値が、設定ファイルがまだないとき / 項目が足りないときの値になる
/// ・画面（ViewModel）と同じ形にする必要はない。ViewModel 側の LoadFrom / OnXxxChanged で対応付ける
/// </summary>
public class AppSettings
{
    public GeneralSettings General { get; set; } = new();
    public AppearanceSettings Appearance { get; set; } = new();

    /// <summary>「一覧」ペインの行（ItemSettings.cs）</summary>
    public List<ItemData> Items { get; set; } = new();

    /// <summary>「一覧」ペインの絞り込みのプリセット（ItemSettings.cs）</summary>
    public List<ItemFilterPreset> ItemFilters { get; set; } = new();

    /// <summary>波形（WaveformSettings.cs）</summary>
    public WaveformFile Waveforms { get; set; } = new();

    /// <summary>全デバイス共通の設定項目と、デバイスごとの値（SharedSettings.cs）</summary>
    public SharedSettings<DeviceData> DeviceSettings { get; set; } = new();

    /// <summary>
    /// チャンネルごとの設定（ChannelSettings.cs）。enum をキーにした辞書の例。
    /// 一度も変えていないチャンネルは入っていない（読むときは GetValueOrDefault で初期値にする）
    /// </summary>
    public Dictionary<Channel, ChannelSettings> Channels { get; set; } = new();
}

/// <summary>設定 → 全般</summary>
public class GeneralSettings
{
    public string UserName { get; set; } = "";

    /// <summary>つなぐサーバーの URL（上部の右端の、接続の状態の表示をクリックしたときに使う）</summary>
    public string ServerUrl { get; set; } = "http://localhost:5080";

    /// <summary>自動保存の設定（入れ子のクラスでひとまとめにして保存する例）</summary>
    public AutoSaveOptions AutoSave { get; set; } = new();
}

/// <summary>
/// 自動保存の設定（「全般」ページの「自動保存する」とその詳細設定）。
/// JSON では "AutoSave": { "Enabled": true, "Interval": 5, "OnClose": true } になる。
/// クラスなので、中の項目は s.General.AutoSave.Interval = 10; のように直接書き換えられる。
/// </summary>
public class AutoSaveOptions
{
    public bool Enabled { get; set; } = true;
    public int Interval { get; set; } = 5;       // 分
    public bool OnClose { get; set; } = true;
}

/// <summary>設定 → 外観</summary>
public class AppearanceSettings
{
    public double FontSize { get; set; } = 12;

    /// <summary>色のテーマ（JSON には "Slate" のように名前で保存される）</summary>
    public AppTheme Theme { get; set; } = AppTheme.Slate;
}

/// <summary>
/// 色のテーマ。名前は Styles/Colors/ のファイル名（Slate.xaml など）と同じにすること。
/// 増やすときは、色のファイル・MainWindow.xaml.cs の CreateDockTheme に足す（設定ページの一覧は、ここから自動で作る）。
/// [Description] は設定ページのコンボボックスに出す名前（App.xaml の DataTemplate と Converters/EnumDescriptionConverter で表示する）。
/// 起動時に読み込むものは AppearanceService.LoadStyles
/// </summary>
public enum AppTheme
{
    /// <summary>少し青みのあるダーク（VS の「クール スレート」風）</summary>
    [Description("スレート（青みのダーク）")]
    Slate,

    /// <summary>灰色のダーク（VS のダーク）</summary>
    [Description("ダーク")]
    Dark,

    /// <summary>ライト（VS のライト）</summary>
    [Description("ライト")]
    Light,

    /// <summary>
    /// 標準（WPF のデフォルトの見た目）。Styles/Theme.xaml を読み込まないので、ほかのテーマとの切り替えは再起動後に反映される
    /// </summary>
    [Description("標準（WPF のデフォルト）")]
    Standard,
}
