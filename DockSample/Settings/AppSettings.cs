using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace DockSample.Settings;

/// <summary>
/// 保存する設定（ただのデータ）。設定フォルダの中に、セクションごとのファイルとして保存される
/// （General → general.json、Appearance → appearance.json、Items → items.json、Waveforms → waveforms.json、
/// DeviceSettings → device-settings.json。対応は JsonSettingsService.Sections）。
/// ・ここに書いた初期値が、設定ファイルがまだないとき / 項目が足りないときの値になる
/// ・画面（ViewModel）と同じ形にする必要はない。ViewModel 側の LoadFrom / OnXxxChanged で対応付ける
/// ・[DisplayName] / [Description] / [Range] などの属性は、設定ペインの「All settings」タブが画面を作るのに使う
///   （AllSettingsPageViewModel。属性がなくても、プロパティ名から項目名を作って表示する）
/// </summary>
public class AppSettings
{
    public GeneralSettings General { get; set; } = new();
    public AppearanceSettings Appearance { get; set; } = new();

    // Lists and nested tables need their own editors (the item list, waveform editor...),
    // so the generated "All settings" page leaves them out, as VS Code does with complex settings.

    /// <summary>「一覧」ペインの行（ItemSettings.cs）</summary>
    [Browsable(false)]
    public List<ItemData> Items { get; set; } = new();

    /// <summary>波形（WaveformSettings.cs）</summary>
    [Browsable(false)]
    public WaveformFile Waveforms { get; set; } = new();

    /// <summary>全デバイス共通の設定項目と、デバイスごとの値（SharedSettings.cs）</summary>
    [Browsable(false)]
    public SharedSettings<DeviceData> DeviceSettings { get; set; } = new();
}

/// <summary>設定 → 全般</summary>
public class GeneralSettings
{
    [Description("Your name. Required, up to 20 characters.")]
    [Required, MaxLength(20)]
    public string UserName { get; set; } = "";

    /// <summary>
    /// 例：実行時に決まる選択肢（デバイス名）から選ぶ項目。「All settings」タブでコンボボックスになる。
    /// まだアプリのどこからも使っていない（選択肢を自動で出す仕組みの見本）
    /// </summary>
    [Description("Device to use by default. Example of a drop-down filled at run time; not used by the app yet.")]
    [ChoicesFrom(typeof(DeviceNameChoices))]
    public string DefaultDevice { get; set; } = "";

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
    [Description("Save changes automatically at a fixed interval.")]
    public bool Enabled { get; set; } = true;

    [DisplayName("Interval (minutes)")]
    [Description("How often to save automatically.")]
    [Range(1, 60)]
    public int Interval { get; set; } = 5;       // 分

    [DisplayName("Save on close")]
    [Description("Also save when the app closes.")]
    public bool OnClose { get; set; } = true;
}

/// <summary>設定 → 外観</summary>
public class AppearanceSettings
{
    [Description("Base font size of the whole app. Changes apply immediately.")]
    [Range(8.0, 32.0), SettingStep(0.5)]
    public double FontSize { get; set; } = 12;

    /// <summary>色のテーマ（JSON には "Slate" のように名前で保存される）</summary>
    [Description("Color theme. Switching to or from Standard takes effect after saving and restarting.")]
    public AppTheme Theme { get; set; } = AppTheme.Slate;
}

/// <summary>
/// 色のテーマ。名前は Styles/Colors/ のファイル名（Slate.xaml など）と同じにすること。
/// 増やすときは、色のファイル・MainWindow.xaml.cs の CreateDockTheme・設定ページの一覧（AppearancePageViewModel.Themes）に足す。
/// 起動時に読み込むものは AppearanceService.LoadStyles
/// </summary>
public enum AppTheme
{
    /// <summary>少し青みのあるダーク（VS の「クール スレート」風）</summary>
    [Description("Slate (bluish dark)")]
    Slate,

    /// <summary>灰色のダーク（VS のダーク）</summary>
    [Description("Dark")]
    Dark,

    /// <summary>ライト（VS のライト）</summary>
    [Description("Light")]
    Light,

    /// <summary>
    /// 標準（WPF のデフォルトの見た目）。Styles/Theme.xaml を読み込まないので、ほかのテーマとの切り替えは再起動後に反映される
    /// </summary>
    [Description("Standard (WPF default)")]
    Standard,
}
