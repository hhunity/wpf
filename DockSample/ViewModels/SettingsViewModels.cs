using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DockSample.Services;
using DockSample.Settings;

namespace DockSample.ViewModels;

/// <summary>
/// 設定ペインの左タブ1ページ分の基底。
/// 入力のルールは OnXxxChanged にコードで書き、SetError で出す（ValidatingObject）。
///
/// 設定（AppSettings）との対応付けは各ページで手書きする：
///   ・設定 → 画面 : LoadFrom（起動時と「元に戻す」「開く」のときに呼ばれる）
///   ・画面 → 設定 : 各プロパティの OnXxxChanged で Write("General.UserName", ...) を呼ぶ
/// 項目を追加したら [ObservableProperty]・OnXxxChanged・LoadFrom の3か所を書くこと。
/// </summary>
public abstract class SettingsPageViewModel : ValidatingObject
{
    protected SettingsPageViewModel(string header, ISettingsService settings)
    {
        Header = header;
        SettingsService = settings;

        // エラーが増減したら、ツールチップ用の文字列も更新する
        ErrorsChanged += (_, _) => OnPropertyChanged(nameof(ErrorSummary));

        // 「元に戻す」「開く」で設定が差し替わったら、読み直す
        settings.Reloaded += (_, _) => Load();

        // 設定が変わった・保存した → このページが「保存したときから変わっているか」を確かめ直す（タブの ●）
        settings.Changed += (_, _) => UpdateModified();
        settings.Saved += (_, _) => UpdateModified();
    }

    protected ISettingsService SettingsService { get; }

    /// <summary>タブに表示する名前（\n で改行できる）</summary>
    public string Header { get; }

    /// <summary>タブのツールチップに出すエラー内容</summary>
    public string? ErrorSummary => HasErrors
        ? string.Join("\n", Issues.Where(i => i.Severity == IssueSeverity.Error).Select(i => i.Message))
        : null;

    /// <summary>設定 → 画面。各ページで、設定の値を ViewModel のプロパティに入れる</summary>
    protected abstract void LoadFrom(AppSettings s);

    /// <summary>このページが受け持つ、設定の部分（s.General など）。保存したときと比べて、タブに ● を出すのに使う</summary>
    protected abstract object GetSection(AppSettings s);

    /// <summary>このページの設定が、保存したときから変わっているか（タブに ● を出す。元の値に戻せば消える）</summary>
    public bool IsModified
    {
        get => _isModified;
        private set => SetProperty(ref _isModified, value);
    }
    private bool _isModified;

    // 設定の部分を JSON にして比べる（項目を増やしても、ここを直さなくてよいように）。
    // 保存したときの値は ISettingsService.GetSaved が毎回 JSON から作るので、変わるたびに読むことになるが、設定は小さいので気にならない
    private void UpdateModified()
    {
        var options = JsonSettingsService.JsonOptions;
        IsModified = JsonSerializer.Serialize(GetSection(SettingsService.Current), options)
                     != JsonSerializer.Serialize(GetSection(SettingsService.GetSaved()), options);
    }

    /// <summary>
    /// 設定を読み込む。派生クラスのコンストラクタの最後で呼ぶこと
    /// （基底のコンストラクタから呼ぶと、派生クラスのフィールドがまだ準備できていない）
    ///
    /// 読み込んだ値で OnXxxChanged → Write が呼ばれるが、
    /// ・「元に戻す」「開く」での読み直し中は、ISettingsService.Edit が無視する
    /// ・起動時は同じ値を書き戻すだけなので、設定は変わらず、Undo の記録も残らない
    /// </summary>
    protected void Load()
    {
        LoadFrom(SettingsService.Current);
        UpdateModified();
    }

    /// <summary>
    /// 画面 → 設定。OnXxxChanged から呼び、設定に書き写して「未保存の変更」を更新する（Undo も記録される）。
    /// 同じ key の続けての変更（文字入力など）は1回分の Undo にまとまる。
    /// </summary>
    /// <param name="key">
    /// AppSettings の中のデータの場所（"General.UserName"）。ほかのペインは ISettingsService.Changed を
    /// この場所で聞き分けるので、ページのクラス名に合わせてはいけない。
    /// </param>
    protected void Write(string key, Action<AppSettings> write) =>
        SettingsService.Edit(key, write, this);
}

// ---- 全般 ----
public partial class GeneralPageViewModel : SettingsPageViewModel
{
    public GeneralPageViewModel(ISettingsService settings) : base("全般", settings)
    {
        Load();
        // Load は初期値と違う値のときしか OnXxxChanged を呼ばないので、ここで1回確かめる
        // （起動直後から、未入力のユーザー名をエラーとして出すため）
        ValidateUserName();
        ValidateAutoSaveInterval();
    }

    // 設定 → 画面（プロパティと同じ順に並べておくと、書き忘れに気付きやすい）
    protected override object GetSection(AppSettings s) => s.General;

    protected override void LoadFrom(AppSettings s)
    {
        UserName         = s.General.UserName;
        ServerUrl        = s.General.ServerUrl;
        AutoSave         = s.General.AutoSave.Enabled;
        AutoSaveInterval = s.General.AutoSave.Interval;
        SaveOnClose      = s.General.AutoSave.OnClose;
    }

    // ---- ユーザー名 ----
    [ObservableProperty] private string _userName = "";

    partial void OnUserNameChanged(string value)
    {
        Write("General.UserName", s => s.General.UserName = value);
        ValidateUserName();
    }

    private void ValidateUserName() => SetError(nameof(UserName),
        string.IsNullOrWhiteSpace(UserName) ? "ユーザー名は必須です"
        : UserName.Length > 20 ? "ユーザー名は20文字以内です"
        : null);

    // ---- サーバーの URL ----
    // partial プロパティは初期値を書けない（.NET 9 の SDK）ので null を許し、Load で設定の値を入れる
    [ObservableProperty]
    public partial string? ServerUrl { get; set; }

    partial void OnServerUrlChanged(string? value)
    {
        Write("General.ServerUrl", s => s.General.ServerUrl = value ?? "");
        SetError(nameof(ServerUrl),
            Uri.TryCreate(value?.Trim(), UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"
                ? null
                : "Enter a URL that starts with http:// or https://");
    }

    // ---- 自動保存（チェックボックスと、下に出てくる詳細設定の両方がこれを見る） ----
    [ObservableProperty] private bool _autoSave = true;

    partial void OnAutoSaveChanged(bool value)
    {
        Write("General.AutoSave.Enabled", s => s.General.AutoSave.Enabled = value);
        ValidateAutoSaveInterval();   // OFF の間は保存間隔が隠れるので、そのエラーも消す
    }

    // ---- 自動保存が ON のときだけ表示される設定 ----
    [ObservableProperty] private int _autoSaveInterval = 5;

    partial void OnAutoSaveIntervalChanged(int value)
    {
        Write("General.AutoSave.Interval", s => s.General.AutoSave.Interval = value);
        ValidateAutoSaveInterval();
    }

    // 隠れている項目のエラーでタブに印が出ないよう、自動保存が ON のときだけ確かめる
    private void ValidateAutoSaveInterval() => SetError(nameof(AutoSaveInterval),
        AutoSave && AutoSaveInterval is < 1 or > 60 ? "保存間隔は 1～60 分で指定してください" : null);

    [ObservableProperty] private bool _saveOnClose = true;

    partial void OnSaveOnCloseChanged(bool value) =>
        Write("General.AutoSave.OnClose", s => s.General.AutoSave.OnClose = value);
}

// ---- 外観 ----
public partial class AppearancePageViewModel : SettingsPageViewModel
{
    private readonly IAppearanceService _appearance;

    public AppearancePageViewModel(IAppearanceService appearance, ISettingsService settings)
        : base("外観と\nフォント設定", settings)
    {
        _appearance = appearance;
        Load();   // FontSize が変われば OnFontSizeChanged が呼ばれ、起動時に文字サイズも反映される
        ValidateFontSize();
    }

    protected override object GetSection(AppSettings s) => s.Appearance;

    protected override void LoadFrom(AppSettings s)
    {
        FontSize = s.Appearance.FontSize;
        Theme = s.Appearance.Theme;
    }

    // ---- テーマ ----
    /// <summary>テーマの選択肢（コンボボックスに並べる順）</summary>
    public IReadOnlyList<ThemeOption> Themes { get; } =
    [
        new(AppTheme.Slate, "スレート（青みのダーク）"),
        new(AppTheme.Dark, "ダーク"),
        new(AppTheme.Light, "ライト"),
        new(AppTheme.Standard, "標準（WPF のデフォルト）"),
    ];

    /// <summary>選んでいるテーマ。変えるとその場で画面の色が変わる</summary>
    [ObservableProperty]
    public partial AppTheme Theme { get; set; }

    partial void OnThemeChanged(AppTheme value)
    {
        Write("Appearance.Theme", s => s.Appearance.Theme = value);
        _appearance.ApplyTheme(value);   // 再起動が要るテーマなら何もしない（保存だけされて、次の起動で反映される）
        OnPropertyChanged(nameof(NeedsRestart));
    }

    /// <summary>選んだテーマは再起動しないと反映されない（「標準」とほかのテーマの間の切り替え）</summary>
    public bool NeedsRestart => _appearance.NeedsRestart(Theme);

    // ---- 文字サイズ ----
    [ObservableProperty] private double _fontSize = 12;

    partial void OnFontSizeChanged(double value)
    {
        Write("Appearance.FontSize", s => s.Appearance.FontSize = value);
        ValidateFontSize();

        // 範囲内の値になったら、アプリ全体の文字サイズに反映する
        if (!HasError(nameof(FontSize)))
            _appearance.ApplyBaseFontSize(value);
    }

    private void ValidateFontSize() => SetError(nameof(FontSize),
        FontSize is < 8 or > 32 ? "フォントサイズは 8～32 で指定してください" : null);
}

/// <summary>テーマの選択肢（コンボボックスの1行）</summary>
public record ThemeOption(AppTheme Value, string Name);

// ---- 設定ペイン本体（左にタブ） ----
public partial class SettingsViewModel : PaneViewModel
{
    private readonly ISettingsService _settings;
    private readonly IDialogService _dialogs;

    /// <param name="pages">DI に SettingsPageViewModel として登録したページ（登録順にタブが並ぶ）</param>
    public SettingsViewModel(IEnumerable<SettingsPageViewModel> pages, ISettingsService settings, IDialogService dialogs)
        : base("Tool_Settings", "設定", DockLocation.Right)
    {
        _settings = settings;
        _dialogs = dialogs;
        Pages = new ObservableCollection<SettingsPageViewModel>(pages);
        _selectedPage = Pages.FirstOrDefault();

        // どれかのページのエラー状態が変わったら、ペイン全体の HasErrors も通知する
        // SetError はメッセージだけ変わったときも HasErrors を通知するので、中身の変化もこれで拾える
        foreach (var page in Pages)
            page.PropertyChanged += OnPagePropertyChanged;

        // 未保存の変更の有無が変わったら、表示とボタンの押せる/押せないを更新する
        _settings.PropertyChanged += (_, e) =>
        {
            switch (e.PropertyName)
            {
                case nameof(ISettingsService.IsDirty):
                    OnPropertyChanged(nameof(IsDirty));
                    SaveCommand.NotifyCanExecuteChanged();
                    RevertCommand.NotifyCanExecuteChanged();
                    break;
                case nameof(ISettingsService.CanUndo):
                    UndoCommand.NotifyCanExecuteChanged();
                    break;
                case nameof(ISettingsService.CanRedo):
                    RedoCommand.NotifyCanExecuteChanged();
                    break;
                case nameof(ISettingsService.FolderPath):
                    OnPropertyChanged(nameof(FolderPath));
                    OnPropertyChanged(nameof(FolderName));
                    SaveCommand.NotifyCanExecuteChanged();   // 保存先が決まったかで押せる条件が変わる
                    break;
            }
        };
    }

    /// <summary>最後に保存してから変更があるか（「未保存」の表示に使う）</summary>
    public bool IsDirty => _settings.IsDirty;

    /// <summary>今開いている設定フォルダ（フルパス。ツールチップ用）。未保存なら null</summary>
    public string? FolderPath => _settings.FolderPath;

    /// <summary>今開いている設定フォルダの名前（表示用）</summary>
    public string FolderName => _settings.FolderPath is { } folder ? new DirectoryInfo(folder).Name : "（未保存）";

    /// <summary>
    /// 保存：今のファイルに上書き。まだ保存先が決まっていなければ、保存先を聞く。
    /// （変更がある、または保存先が未定）かつ エラーがないときだけ押せる
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save() => _settings.SaveInteractive(_dialogs);
    private bool CanSave() => (_settings.IsDirty || _settings.FolderPath is null) && !HasErrors;

    /// <summary>名前を付けて保存：保存先を選ぶ。エラーがないときだけ押せる</summary>
    [RelayCommand(CanExecute = nameof(CanSaveAs))]
    private void SaveAs() => _settings.SaveInteractive(_dialogs, askPath: true);
    private bool CanSaveAs() => !HasErrors;

    /// <summary>開く：別の設定フォルダを読み込む</summary>
    [RelayCommand]
    private void Open()
    {
        if (_settings.IsDirty &&
            !_dialogs.Confirm("保存していない変更は失われます。別の設定フォルダを開きますか？"))
            return;

        var folder = _dialogs.ShowSelectFolder("開く設定フォルダを選択", _settings.FolderPath);
        if (folder is null) return;   // キャンセル

        if (!_settings.Open(folder))
            _dialogs.ShowError(
                "設定フォルダとして読み込めませんでした。\n" +
                "設定ファイル（general.json など）が入ったフォルダを選んでください。\n\n" +
                (_settings.LoadProblem ?? folder));
        else if (_settings.LoadProblem is { } problem)
            _dialogs.ShowWarning(problem);   // 開けたが、壊れたファイルの代わりに .bak を使った など
    }

    /// <summary>元に戻す（Ctrl+Z）：1つ前の状態に戻す</summary>
    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo() => _settings.Undo();
    private bool CanUndo() => _settings.CanUndo;

    /// <summary>やり直し（Ctrl+Y）：元に戻した分をやり直す</summary>
    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo() => _settings.Redo();
    private bool CanRedo() => _settings.CanRedo;

    /// <summary>保存した状態に戻す：最後に保存した状態にまとめて戻す。変更があるときだけ押せる</summary>
    [RelayCommand(CanExecute = nameof(CanRevert))]
    private void Revert() => _settings.Revert();
    private bool CanRevert() => _settings.IsDirty;

    public ObservableCollection<SettingsPageViewModel> Pages { get; }

    [ObservableProperty] private SettingsPageViewModel? _selectedPage;

    /// <summary>どれかのページにエラーがあれば true（上部のボタンに印を出す）</summary>
    public override bool HasErrors => Pages.Any(p => p.HasErrors);

    /// <summary>エラー一覧に出す中身。クリックで設定ペインを開いて、そのページ（タブ）を選ぶ</summary>
    public override IEnumerable<ErrorItem> GetErrorItems() =>
        Pages.SelectMany(page => page.Issues.Select(issue => new ErrorItem(
            Title,
            page.Header.Replace("\n", " "),
            issue.Message,
            () => { Show(); SelectedPage = page; },
            page,
            issue.PropertyName,
            issue.Severity)));

    private void OnPagePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SettingsPageViewModel.HasErrors))
        {
            OnPropertyChanged(nameof(HasErrors));
            SaveCommand.NotifyCanExecuteChanged();     // エラーがある間は保存できない
            SaveAsCommand.NotifyCanExecuteChanged();
        }
    }
}
