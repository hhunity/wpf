using System.ComponentModel;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using CommunityToolkit.Mvvm.ComponentModel;
using DockSample.Settings;
using NLog;

namespace DockSample.Services;

/// <summary>アプリの設定（AppSettings）の読み込み・保存・別ファイルを開く・Undo/Redo</summary>
public interface ISettingsService : INotifyPropertyChanged
{
    /// <summary>
    /// 現在の設定（編集中の値）。各 ViewModel はこれを読み書きする。
    /// 「元に戻す」「開く」で丸ごと差し替わるので、中のオブジェクトを変数に覚えておかず、毎回 Current から辿ること。
    /// </summary>
    AppSettings Current { get; }

    /// <summary>
    /// 今開いている設定フォルダのパス（「保存」の保存先）。中にセクションごとの JSON が入る。
    /// まだ一度も保存していない（保存先が決まっていない）ときは null。
    /// </summary>
    string? FolderPath { get; }

    /// <summary>最後に保存（または読み込み）してから変更があるか</summary>
    bool IsDirty { get; }

    /// <summary>今のフォルダ（FolderPath）に上書き保存する。保存先が決まっていない・失敗したら false</summary>
    bool Save();

    /// <summary>指定したフォルダに保存し（なければ作る）、以降はそのフォルダを使う。成功したら true</summary>
    bool SaveAs(string folder);

    /// <summary>
    /// 指定したフォルダの設定を読み込み、以降はそのフォルダを使う。
    /// 設定ファイルが1つもない・読めないファイルがあるときは false（今の設定はそのまま）
    /// </summary>
    bool Open(string folder);

    /// <summary>フォルダに、このアプリの設定ファイルが1つでもあるか（上書き確認に使う）</summary>
    bool HasSettingsFiles(string folder);

    /// <summary>
    /// 最後の読み込み（起動時・開く）で起きた問題の説明。問題がなければ null。
    /// 読めなかった・壊れたファイルの代わりに前回の保存内容（.bak）を使った、などを画面側でダイアログに出すのに使う
    /// </summary>
    string? LoadProblem { get; }

    /// <summary>Current を最後に保存（または読み込み）した状態に戻す（これも Undo で取り消せる）</summary>
    void Revert();

    /// <summary>1つ前の状態に戻せるか / やり直せるか</summary>
    bool CanUndo { get; }
    bool CanRedo { get; }

    /// <summary>
    /// Current を書き換える。書き換える前の状態を Undo 用に記録してから edit を呼び、「未保存の変更」を更新する。
    /// ・同じ key の変更が短い間に続いた場合（文字入力・数値の連続増減など）は、1回分の Undo にまとめる（merge が true のとき）
    /// ・Reloaded の最中（各 ViewModel が読み直した値を自分のプロパティに入れているだけ）に来た Edit は無視する
    /// ・書き換えたあとに Changed を出す
    /// </summary>
    /// <param name="key">
    /// AppSettings の中のデータの場所（"General.UserName"、"Items.{id}.Name"）。
    /// Changed を受ける側がこれで聞き分けるので、ViewModel ではなくデータの名前にする。
    /// </param>
    /// <param name="edit">Current を書き換える処理</param>
    /// <param name="source">変えているのは誰か（普通は <c>this</c>）。そのまま Changed に渡す</param>
    /// <param name="merge">
    /// 同じ key の続けての変更と1回分の Undo にまとめてよいか。追加・削除・インポートのように、
    /// 1回ずつ戻したい操作は false にする（key に動作名や乱数を入れて、まとまらないようにしない）
    /// </param>
    void Edit(string key, Action<AppSettings> edit, object? source = null, bool merge = true);

    /// <summary>
    /// using で囲んだ間の Edit を、1回分の Undo にまとめる（貼り付けで何セルも書き換えるときなど）。
    /// 書き換えは Edit ごとにすぐ行い、Changed も Edit ごとに出る。まとめるのは Undo の記録だけ。
    /// 行のセッターの中で Edit を呼んでいる作りでも、セッターを変えずに使える。入れ子にしてもよい
    /// </summary>
    /// <example>
    /// using (_settings.BeginBatch())
    /// {
    ///     foreach (var row in rows) row.Name = "x";   // セッターの中の Edit は、全部で1回分になる
    /// }
    /// </example>
    IDisposable BeginBatch();

    /// <summary>1つ前の状態に戻す / Undo で戻した分をやり直す</summary>
    void Undo();
    void Redo();

    /// <summary>「保存した状態に戻す」「開く」「Undo/Redo」で Current が差し替わった（各 ViewModel は値を読み直す）</summary>
    event EventHandler? Reloaded;

    /// <summary>保存に成功した（「保存した状態」が今の内容になった）</summary>
    event EventHandler? Saved;

    /// <summary>
    /// Edit のたびに出る。ほかのペインが変えたデータに、保存を待たずについていくため。
    /// Current が丸ごと差し替わるとき（Undo・Redo・開く・保存した状態に戻す）は出ない。そちらは Reloaded を聞く。
    /// 受けている最中の Edit は、Reloaded のときと同じく無視する。値をプロパティに読み直したときに、
    /// それが新しい変更や余計な Undo として跳ね返らないようにするため。
    /// </summary>
    event EventHandler<SettingsChangedEventArgs>? Changed;

    /// <summary>最後に保存（または読み込み）した状態のコピー（「新規」「編集済み」の判定に使う）</summary>
    AppSettings GetSaved();
}

/// <summary>
/// 設定を「フォルダ＋セクションごとの JSON ファイル」で保存する。
///
///   MyProject/
///   ├─ general.json      ← AppSettings.General
///   ├─ appearance.json   ← AppSettings.Appearance
///   ├─ items.json        ← AppSettings.Items（「一覧」ペインの行）
///   ├─ item-filters.json ← AppSettings.ItemFilters（「一覧」ペインの絞り込みのプリセット）
///   └─ waveforms.json    ← AppSettings.Waveforms（波形）
///
/// ・どのセクションをどのファイルに入れるかは Sections の一覧で決める（増やすときは1行足す）
/// ・読み込み時、フォルダにないファイルのセクションは初期値になる（後からセクションを増やしても古いフォルダを開ける）
/// ・メモリ上では1つの AppSettings として扱う（Undo・変更の有無の判定は設定全体の JSON で行う）
/// ・「開く」「名前を付けて保存」で使ったフォルダは last-folder.txt に覚えておき、次回起動時にそれを開く
/// ・覚えているフォルダがなければ、保存先が決まっていない状態（FolderPath = null）で初期値から始める
///   （以前の版の %LocalAppData%\DockSample\settings.json があれば、その内容を読み込む。保存先は未定のまま）
/// </summary>
public partial class JsonSettingsService : ObservableObject, ISettingsService
{
    private static readonly string AppDataDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DockSample");

    /// <summary>以前の版の保存先（1ファイルに全部入り）。見つかれば起動時に内容だけ読み込む</summary>
    private static readonly string LegacyFilePath = Path.Combine(AppDataDir, "settings.json");

    /// <summary>最後に使った設定フォルダのパスを覚えておくファイル</summary>
    private static readonly string LastFolderRecord = Path.Combine(AppDataDir, "last-folder.txt");

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,                            // 人が読める形で保存
        Converters =
        {
            new JsonStringEnumConverter(),        // enum を数字ではなく名前で保存
            new DeviceSettingTableConverter(),    // SettingTable<DeviceData> の中身をデバイス名で決めた型で読む
        },
        PropertyNameCaseInsensitive = true,                          // キーの大文字小文字の違いを許す
        NumberHandling = JsonNumberHandling.AllowReadingFromString,  // "5" のような文字列の数値も読める
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,       // 日本語を \uXXXX にせず保存

        // abstract な基底クラスで宣言したプロパティも、派生クラスの値まで書く（派生クラスは自動で登録。Settings/AutoDerivedTypes.cs）
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { AutoDerivedTypes.Modify } },
    };

    /// <summary>設定ファイルと同じ JSON の書き方（波形のエクスポート・インポートなど、設定の一部を別ファイルに読み書きするとき用）</summary>
    public static JsonSerializerOptions JsonOptions => Options;

    // ===== セクション ⇔ ファイル の対応 =====

    /// <summary>1ファイル分：ファイル名と、そのセクションの書き出し・読み込み方</summary>
    private sealed record Section(
        string FileName,
        Func<AppSettings, string> Write,
        Action<AppSettings, string> Read);

    private static Section Map<T>(string fileName, Func<AppSettings, T> get, Action<AppSettings, T> set)
        where T : new() =>
        new(fileName,
            s => JsonSerializer.Serialize(get(s), Options),
            (s, json) => set(s, JsonSerializer.Deserialize<T>(json, Options) ?? new T()));

    /// <summary>
    /// フォルダに保存するファイルの一覧。セクションを増やしたら、ここに1行足す。
    /// </summary>
    private static readonly Section[] Sections =
    {
        Map("general.json",    s => s.General,    (s, v) => s.General = v),
        Map("appearance.json", s => s.Appearance, (s, v) => s.Appearance = v),
        Map("items.json",      s => s.Items,      (s, v) => s.Items = v),
        Map("item-filters.json", s => s.ItemFilters, (s, v) => s.ItemFilters = v),
        Map("waveforms.json",  s => s.Waveforms,  (s, v) => s.Waveforms = v),
        Map("device-settings.json", s => s.DeviceSettings, (s, v) => s.DeviceSettings = v),
        Map("channels.json",   s => s.Channels,   (s, v) => s.Channels = v),
    };

    private readonly ILogService _log;

    /// <summary>最後に保存した（または読み込んだ）内容</summary>
    private string _savedJson;

    // ===== Undo / Redo =====
    // 変更のたびに「変更前の設定全体」を JSON にして積む。設定は小さいので丸ごと記録で十分。

    /// <summary>同じ項目の変更をこの時間内なら1回分にまとめる</summary>
    private static readonly TimeSpan MergeWindow = TimeSpan.FromSeconds(1.5);

    /// <summary>Undo / Redo で戻れる回数の上限（1回分 = 設定全体の JSON 1つ。古いものから捨てる）</summary>
    private const int MaxHistory = 50;

    private readonly HistoryStack<string> _undo = new(MaxHistory);
    private readonly HistoryStack<string> _redo = new(MaxHistory);
    private string? _lastKey;
    private DateTime _lastTime;

    /// <summary>BeginBatch の中なら 1 以上（入れ子の深さ）</summary>
    private int _batchDepth;

    /// <summary>BeginBatch の中で、もう Undo を記録したか（最初の Edit だけ記録する）</summary>
    private bool _batchRecorded;

    public JsonSettingsService(ILogService log)
    {
        _log = log;

        // 前回使ったフォルダ → なければ保存先なし（以前の版のファイルがあれば内容だけ読み込む）
        FolderPath = ReadLastFolder();
        if (FolderPath is not null)
        {
            var loaded = TryReadFolder(FolderPath);
            if (loaded is null)   // 読めなければ初期値（次の保存で上書きされる）ので、画面で知らせる
                LoadProblem = (LoadProblem ?? $"設定を読み込めませんでした。\n{FolderPath}") +
                              "\n\n初期値で起動しました。このまま保存すると、このフォルダの設定ファイルは上書きされます。";
            Current = loaded ?? new AppSettings();
        }
        else
        {
            Current = TryReadLegacyFile() ?? new AppSettings();
        }
        _savedJson = Serialize(Current);
    }

    public AppSettings Current { get; private set; }

    public string? LoadProblem { get; private set; }

    [ObservableProperty] private string? _folderPath;
    [ObservableProperty] private bool _isDirty;
    [ObservableProperty] private bool _canUndo;
    [ObservableProperty] private bool _canRedo;

    public event EventHandler? Reloaded;
    public event EventHandler? Saved;
    public event EventHandler<SettingsChangedEventArgs>? Changed;

    public AppSettings GetSaved() =>
        JsonSerializer.Deserialize<AppSettings>(_savedJson, Options) ?? new AppSettings();

    /// <summary>Reloaded / Changed を出している最中か（このあいだの Edit は無視する）</summary>
    private bool _reloading;

    public void Edit(string key, Action<AppSettings> edit, object? source = null, bool merge = true)
    {
        if (_reloading) return;   // 読み直しで値を入れているだけなので、書き戻さない
        RecordUndo(key, merge);
        edit(Current);
        NotifyChanged();
        RaiseChanged(new SettingsChangedEventArgs(key, source));
    }

    /// <summary>Reloaded を出す。各 ViewModel が読み直している間に来た Edit は無視する</summary>
    private void RaiseReloaded()
    {
        _reloading = true;
        try { Reloaded?.Invoke(this, EventArgs.Empty); }
        finally { _reloading = false; }
    }

    // Reloaded と同じ守り。受ける側が新しい値をプロパティに写すと、そのセッターがまた Edit を呼ぶ。
    // それを通すと、誰もしていない操作が Undo に記録されてしまう。
    private void RaiseChanged(SettingsChangedEventArgs e)
    {
        _reloading = true;
        try { Changed?.Invoke(this, e); }
        finally { _reloading = false; }
    }

    /// <summary>Current が変わったあとに呼ぶ（IsDirty を再計算する）</summary>
    private void NotifyChanged()
    {
        var json = Serialize(Current);
        IsDirty = json != _savedJson;

        // 変更した結果が直前の Undo 記録と同じ（例：チェックを付けてすぐ外した）なら、
        // 戻しても何も変わらない記録なので捨てる
        if (_undo.TryPeek(out var top) && top == json)
        {
            _undo.TryPop(out _);
            _lastKey = null;
            _batchRecorded = false;   // まとめている途中で元に戻った → 次の Edit でまた記録する
            UpdateUndoState();
        }
    }

    /// <summary>
    /// 変更の直前に呼ぶ。今の状態を Undo 用に記録する。
    /// 同じ key の変更が短い間に続いた場合は、1回分にまとめる。
    /// merge が false の変更は必ず1回分として記録し、次の変更もそこにはまとめない。
    /// </summary>
    private void RecordUndo(string key, bool merge)
    {
        if (_batchDepth > 0)
        {
            // まとめている間は、最初の1回だけ記録する（それより後の Edit は、その1回分に含める）
            if (_batchRecorded) return;
            _batchRecorded = true;
            PushUndo();
            return;
        }

        var now = DateTime.Now;
        if (merge && key == _lastKey && now - _lastTime < MergeWindow)
        {
            _lastTime = now;   // 続けての変更：1回分にまとめる（記録しない）
            return;
        }

        PushUndo();
        _lastKey = merge ? key : null;
        _lastTime = now;
    }

    public IDisposable BeginBatch()
    {
        if (_batchDepth++ == 0) _batchRecorded = false;
        return new BatchScope(this);
    }

    private void EndBatch()
    {
        // まとめた分と、このあとの文字入力などが1回分にまとまらないようにする
        if (--_batchDepth == 0) _lastKey = null;
    }

    /// <summary>BeginBatch の戻り値。Dispose でまとめるのを終える（2回 Dispose しても1回分だけ）</summary>
    private sealed class BatchScope(JsonSettingsService owner) : IDisposable
    {
        private JsonSettingsService? _owner = owner;

        public void Dispose()
        {
            _owner?.EndBatch();
            _owner = null;
        }
    }

    public void Undo()
    {
        if (!_undo.TryPop(out var previous)) return;
        _redo.Push(Serialize(Current));
        Restore(previous);
    }

    public void Redo()
    {
        if (!_redo.TryPop(out var next)) return;
        _undo.Push(Serialize(Current));
        Restore(next);
    }

    /// <summary>今の状態を Undo 用に積む（新しい変更をしたら、やり直しの履歴は消える）</summary>
    private void PushUndo()
    {
        _undo.Push(Serialize(Current));
        _redo.Clear();
        UpdateUndoState();
    }

    /// <summary>記録しておいた状態に差し替え、各ページに読み直してもらう</summary>
    private void Restore(string json)
    {
        Current = JsonSerializer.Deserialize<AppSettings>(json, Options) ?? new AppSettings();
        _lastKey = null;   // 戻した直後の変更は、新しい1回分として記録する
        RaiseReloaded();
        IsDirty = Serialize(Current) != _savedJson;   // 保存した状態まで戻れば「未保存」は消える
        UpdateUndoState();
    }

    private void ClearHistory()
    {
        _undo.Clear();
        _redo.Clear();
        _lastKey = null;
        UpdateUndoState();
    }

    private void UpdateUndoState()
    {
        CanUndo = _undo.Count > 0;
        CanRedo = _redo.Count > 0;
    }

    public bool Save() => FolderPath is not null && WriteFolder(FolderPath);

    public bool SaveAs(string folder)
    {
        if (!WriteFolder(folder)) return false;
        FolderPath = folder;
        RememberFolder(folder);
        return true;
    }

    public bool Open(string folder)
    {
        var loaded = TryReadFolder(folder);
        if (loaded is null) return false;

        Current = loaded;
        FolderPath = folder;
        RememberFolder(folder);
        _savedJson = Serialize(Current);
        ClearHistory();                            // 別のフォルダの状態には戻れないようにする
        RaiseReloaded();                           // 各ページに読み直してもらう
        IsDirty = false;
        return true;
    }

    public void Revert()
    {
        // これも1回の変更として記録し、Undo で取り消せるようにする
        PushUndo();

        // 最後に保存した内容で丸ごと差し替え、各 ViewModel に読み直してもらう
        Restore(_savedJson);
        _log.Write("設定を保存した状態に戻しました");
    }

    // ===== フォルダ・ファイル操作 =====

    public bool HasSettingsFiles(string folder) =>
        Directory.Exists(folder) &&
        Sections.Any(sec => File.Exists(Path.Combine(folder, sec.FileName)) ||
                            File.Exists(Path.Combine(folder, sec.FileName + ".bak")));

    /// <summary>
    /// 全セクションをフォルダに保存する。途中で失敗しても、元のファイルが空や書きかけにならないよう、
    ///   1. 全セクションの JSON を先に文字列で作る（ここで失敗してもファイルには触っていない）
    ///   2. それぞれ一時ファイル（xxx.json.tmp）に書く（失敗しても元のファイルは無傷）
    ///   3. 全部書けたら、一時ファイルを本物と差し替える（古いファイルは xxx.json.bak として1つ残す）
    /// の順で書く。
    /// </summary>
    private bool WriteFolder(string folder)
    {
        var temps = new List<(string Temp, string Target)>();
        try
        {
            Directory.CreateDirectory(folder);

            // 1. 先に全部の中身を作る
            var contents = Sections
                .Select(sec => (Target: Path.Combine(folder, sec.FileName), Json: sec.Write(Current)))
                .ToList();

            // 2. 一時ファイルに書く
            foreach (var (target, json) in contents)
            {
                var temp = target + ".tmp";
                File.WriteAllText(temp, json);
                temps.Add((temp, target));
            }

            // 3. 本物と差し替える（あれば古いものを .bak に残す）
            foreach (var (temp, target) in temps)
            {
                if (File.Exists(target))
                    File.Replace(temp, target, target + ".bak");
                else
                    File.Move(temp, target);
            }

            _savedJson = Serialize(Current);
            IsDirty = false;
            Saved?.Invoke(this, EventArgs.Empty);
            _log.Write($"設定を保存しました: {folder}");
            return true;
        }
        catch (Exception ex)
        {
            // 残った一時ファイルを片付ける（差し替える前に失敗したなら、元のファイルはそのまま）
            foreach (var (temp, _) in temps)
            {
                try { if (File.Exists(temp)) File.Delete(temp); }
                catch { /* 片付けに失敗しても、保存の失敗として扱うだけ */ }
            }

            _log.Write($"設定の保存に失敗: {ex.Message}", LogLevel.Warn);   // 失敗したら IsDirty はそのまま
            return false;
        }
    }

    /// <summary>
    /// フォルダの中のファイルを読み、1つの AppSettings にまとめる。
    /// ないファイルのセクションは初期値。設定ファイルが1つもない・読めないファイルがあれば null。
    /// </summary>
    private AppSettings? TryReadFolder(string folder)
    {
        LoadProblem = null;
        try
        {
            var settings = new AppSettings();
            var found = 0;
            var fromBackup = new List<string>();   // .bak から読んだファイル

            foreach (var sec in Sections)
            {
                switch (ReadSection(sec, settings, Path.Combine(folder, sec.FileName)))
                {
                    case ReadFrom.File:
                        found++;
                        break;
                    case ReadFrom.Backup:
                        found++;
                        fromBackup.Add(sec.FileName);
                        break;
                    // ReadFrom.None：本体も .bak もない → このセクションは初期値のまま
                }
            }

            if (found == 0)
            {
                _log.Write($"設定ファイルが見つかりません: {folder}", LogLevel.Warn);
                LoadProblem = $"設定ファイルが見つかりません。\n{folder}";
                return null;
            }

            _log.Write($"設定を読み込みました: {folder}（{found}/{Sections.Length} ファイル）");
            if (fromBackup.Count > 0)
            {
                var files = string.Join(", ", fromBackup);
                _log.Write($"読めなかったため、前回の保存内容（.bak）を使いました: {files}", LogLevel.Warn);
                LoadProblem =
                    $"次の設定ファイルが読めなかったため、1つ前に保存した内容（.bak）を読み込みました。\n{files}\n\n" +
                    "最後の保存で変えた分は戻っている可能性があります。内容を確認して、保存し直してください。";
            }
            return settings;
        }
        catch (Exception ex)
        {
            _log.Write($"設定の読み込みに失敗: {folder} ({ex.Message})", LogLevel.Warn);
            LoadProblem = $"設定を読み込めませんでした（ファイルが壊れている可能性があります）。\n{folder}\n\n{ex.Message}";
            return null;
        }
    }

    /// <summary>セクションをどこから読んだか</summary>
    private enum ReadFrom { None, File, Backup }

    /// <summary>
    /// セクションのファイルを読んで settings に入れる。
    ///   ・xxx.json が読めればそれを使う
    ///   ・xxx.json がない／壊れていて、xxx.json.bak（前回の保存内容）があればそちらを使う
    ///   ・どちらもなければ何もしない（このセクションは初期値のまま）
    /// .bak がないのに壊れている・.bak も壊れているときは例外を投げる（読み込み全体が失敗になる）
    /// </summary>
    private static ReadFrom ReadSection(Section sec, AppSettings settings, string path)
    {
        var backup = path + ".bak";

        if (File.Exists(path))
        {
            try
            {
                sec.Read(settings, File.ReadAllText(path));
                return ReadFrom.File;
            }
            catch when (File.Exists(backup))
            {
                // 壊れているので .bak を試す（下へ）
            }
        }

        if (!File.Exists(backup)) return ReadFrom.None;
        sec.Read(settings, File.ReadAllText(backup));
        return ReadFrom.Backup;
    }

    /// <summary>以前の版の1ファイル形式の設定。なければ・読めなければ null</summary>
    private AppSettings? TryReadLegacyFile()
    {
        try
        {
            if (!File.Exists(LegacyFilePath)) return null;
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(LegacyFilePath), Options);
            _log.Write("以前の版の設定を読み込みました（保存するとフォルダ形式で保存されます）");
            return settings;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>前回使った設定フォルダ。記録がない・フォルダが消えている場合は null</summary>
    private static string? ReadLastFolder()
    {
        try
        {
            if (!File.Exists(LastFolderRecord)) return null;
            var folder = File.ReadAllText(LastFolderRecord).Trim();
            return Directory.Exists(folder) ? folder : null;
        }
        catch
        {
            return null;
        }
    }

    private void RememberFolder(string folder)
    {
        try
        {
            Directory.CreateDirectory(AppDataDir);
            File.WriteAllText(LastFolderRecord, folder);
        }
        catch (Exception ex)
        {
            _log.Write($"最後に使った設定フォルダの記録に失敗: {ex.Message}", LogLevel.Warn);
        }
    }

    private static string Serialize(AppSettings settings) => JsonSerializer.Serialize(settings, Options);
}
