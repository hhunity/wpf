using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq.Dynamic.Core;
using System.Linq.Dynamic.Core.Exceptions;
using System.Text.RegularExpressions;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DockSample.Controls;
using DockSample.Services;
using DockSample.Settings;

namespace DockSample.ViewModels;

/// <summary>
/// 追加できる項目の種類（「追加 ▾」の一覧に並ぶもの）。
/// ToString は DropDownButton の検索に使われるので、名前と分類を返す。
/// </summary>
public record ItemType(string Name, string Category)
{
    public override string ToString() => $"{Name} {Category}";
}

/// <summary>
/// 一覧の1行。値は保存用の ItemData（Settings/ItemSettings.cs）から作り、ToData で書き戻す。
/// 値が変わると Edited を出す（一覧の ViewModel がそれを受けて設定に書き写す）。
/// </summary>
public partial class ItemRowViewModel : ObservableObject
{
    /// <summary>最後に保存した時のこの行（保存したことがない＝新しく追加した行なら null）</summary>
    private ItemData? _saved;

    public ItemRowViewModel(ItemType type, ItemData data)
    {
        Id = data.Id;
        Type = type;
        _name = data.Name;
        _notes = data.Notes;
        _enabled = data.Enabled;

        // 種類に応じた詳細設定。詳細が編集されたら、この行が編集されたことにする
        Details = ItemDetailsBase.Create(type, data.Details);
        Details.PropertyChanged += (_, e) => OnEdited("Details." + e.PropertyName);
    }

    /// <summary>値が変わった（引数は変わった項目の名前。Undo を1回分にまとめるのに使う）</summary>
    public event EventHandler<string>? Edited;

    /// <summary>行を見分ける番号（保存した行との対応に使う）</summary>
    public Guid Id { get; }

    /// <summary>種類（追加時に決まり、変えられない）</summary>
    public ItemType Type { get; }

    /// <summary>種類の名前・分類（絞り込みの式で Type.Name と書かずに済むように置いている）</summary>
    public string TypeName => Type.Name;
    public string Category => Type.Category;

    /// <summary>詳細設定（右側の詳細パネルに表示する。中身は種類の分類によって違う）</summary>
    public ItemDetailsBase Details { get; }

    [ObservableProperty] private string _name;
    [ObservableProperty] private string _notes;
    [ObservableProperty] private bool _enabled;

    partial void OnNameChanged(string value) => OnEdited(nameof(Name));
    partial void OnNotesChanged(string value) => OnEdited(nameof(Notes));
    partial void OnEnabledChanged(bool value) => OnEdited(nameof(Enabled));

    /// <summary>まだ保存していない、新しく追加した行か</summary>
    public bool IsNew => _saved is null;

    /// <summary>保存したときから値（詳細設定を含む）が変わっているか（元の値に戻せば false に戻る）</summary>
    public bool IsModified =>
        _saved is not null &&
        (Name != _saved.Name || Notes != _saved.Notes || Enabled != _saved.Enabled
         || Details.ToData() != _saved.Details);   // record どうしなので中身で比べられる

    /// <summary>表の「状態」列：新 = 未保存の新しい行 / ● = 保存後に編集した / 空 = 保存したまま</summary>
    public string Status => IsNew ? "新" : IsModified ? "●" : "";

    /// <summary>「保存した時の値」を差し替える（起動・保存・開く・Undo のあとに呼ばれる）</summary>
    public void SetSaved(ItemData? saved)
    {
        _saved = saved;
        NotifyStatus();
    }

    /// <summary>今の値を保存用のデータにする</summary>
    public ItemData ToData() => new()
    {
        Id = Id,
        TypeName = Type.Name,
        Category = Type.Category,
        Name = Name,
        Notes = Notes,
        Enabled = Enabled,
        Details = Details.ToData(),
    };

    private void OnEdited(string key)
    {
        Edited?.Invoke(this, key);
        NotifyStatus();
    }

    private void NotifyStatus()
    {
        OnPropertyChanged(nameof(IsNew));
        OnPropertyChanged(nameof(IsModified));
        OnPropertyChanged(nameof(Status));
    }
}

/// <summary>
/// 「一覧」ペイン。上の「追加 ▾」（DropDownButton）で種類を選ぶと、表に1行追加される。
/// 各行：名前・種類・備考・有効・状態の印・削除ボタン
/// 選んだ行の詳細は、表の右側の詳細パネルに表示・編集できる（SelectedItem をそのまま表示）
///
/// 行は設定（AppSettings.Items）の一部として、設定フォルダの items.json に保存される。
/// ・追加・削除・編集のたびに、全行を設定に書き写す（→ 設定ペインの「保存」「元に戻す」「未保存」の印がそのまま効く）
/// ・Undo・開く などで設定が差し替わったら、表を作り直す
/// </summary>
public partial class ItemListViewModel : PaneViewModel, IGridCellEditor
{
    private readonly ISettingsService _settings;
    private readonly IDialogService _dialogs;

    /// <summary>表に出している、Items の見え方（絞り込み・並べ替え）</summary>
    private readonly ICollectionView _view;

    /// <summary>最後に保存した時にあった行の Id（「削除した行」の数を出すのに使う）</summary>
    private HashSet<Guid> _savedIds = new();

    public ItemListViewModel(ISettingsService settings, IDialogService dialogs)
        : base("Document_Items", "項目の一覧", DockLocation.Document, buttonText: "一覧")
    {
        _settings = settings;
        _dialogs = dialogs;

        // 行の追加・削除や、各行の編集状態が変わったら、件数の表示を更新する
        Items.CollectionChanged += OnItemsChanged;

        // 表は Items の既定のビューを表示している（ItemsSource="{Binding Items}"）ので、そこに絞り込みを付ける。
        // Items 自体は全行のまま（保存・元に戻すは全行が相手）で、画面に出す行だけを絞る
        _view = CollectionViewSource.GetDefaultView(Items);
        _view.Filter = Matches;

        // Undo・開く・保存した状態に戻す → 表を作り直す / 保存した → 各行の「新」「●」を消す
        settings.Reloaded += (_, _) => Load();
        settings.Saved += (_, _) => RefreshSaved();

        // Undo / Redo ができるかが変わったら、ボタンの有効・無効を更新する
        settings.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(ISettingsService.CanUndo) or nameof(ISettingsService.CanRedo))
            {
                UndoCommand.NotifyCanExecuteChanged();
                RedoCommand.NotifyCanExecuteChanged();
            }
        };

        Load();
    }

    /// <summary>「追加 ▾」の一覧（数が多いので DropDownButton のスクロール・検索が効く）</summary>
    public IReadOnlyList<ItemType> ItemTypes => AllItemTypes;

    /// <summary>表の行</summary>
    public ObservableCollection<ItemRowViewModel> Items { get; } = new();

    /// <summary>表で選ばれている行（追加した行を選んだ状態にするのに使う）</summary>
    [ObservableProperty] private ItemRowViewModel? _selectedItem;

    /// <summary>
    /// 絞り込みの文字。2通りの書き方がある（空なら全部）
    /// ・ただの文字：名前か備考にその文字を含む行（大文字小文字は区別しない）
    /// ・式（== != &lt; &gt; &amp;&amp; || や .Contains( を含む）：式に合う行。例：Name == "CO" &amp;&amp; Enabled == true
    /// </summary>
    [ObservableProperty]
    public partial string? FilterText { get; set; }

    /// <summary>式が読めなかったときの理由（読めたとき・ただの文字のときは null）</summary>
    [ObservableProperty]
    public partial string? FilterError { get; set; }

    partial void OnFilterTextChanged(string? value)
    {
        BuildExpression(value?.Trim() ?? "");
        RefreshFilter();
        SavePresetCommand.NotifyCanExecuteChanged();
    }

    /// <summary>絞り込み中なら「Showing 3 of 10」、そうでなければ空（画面では空なら隠す）</summary>
    public string FilterSummary => IsFiltering ? $"Showing {_view.Cast<object>().Count()} of {Items.Count}" : "";

    private bool IsFiltering => !string.IsNullOrWhiteSpace(FilterText);

    /// <summary>FilterText が式なら、それを関数にしたもの（ただの文字や、読めなかったときは null）</summary>
    private Func<ItemRowViewModel, bool>? _expression;

    /// <summary>式として読むかどうかの目印。これを含まない文字は、ただの文字として名前・備考から探す</summary>
    private static readonly Regex ExpressionMark = new(@"==|!=|<|>|&&|\|\||\.\w+\(", RegexOptions.Compiled);

    /// <summary>
    /// FilterText が式なら、行を受け取って true/false を返す関数にする（System.Linq.Dynamic.Core）。
    /// 文字を打つたびに作り直すので、打ちかけの式は読めずに FilterError が出る。読めない間は絞り込まない
    /// （打ちかけのたびに表が空になると、何が悪いのか見づらいため）
    /// </summary>
    private void BuildExpression(string text)
    {
        _expression = null;
        FilterError = null;
        if (!ExpressionMark.IsMatch(text)) return;

        try
        {
            _expression = DynamicExpressionParser
                .ParseLambda<ItemRowViewModel, bool>(ParsingConfig.Default, false, text)
                .Compile();
        }
        catch (Exception e) when (e is ParseException or InvalidOperationException or ArgumentException)
        {
            // Name == CO のように引用符を付け忘れると、CO を列の名前として探して「そんな列はない」になるので、書き方を添える
            FilterError = e.Message.StartsWith("No property or field", StringComparison.Ordinal)
                ? $"{e.Message} (put text in quotes, e.g. Name == \"CO\")"
                : e.Message;
        }
    }

    /// <summary>
    /// 絞り込みに合う行か。名前・備考を編集して合わなくなっても、その場では消えない
    /// （Refresh するまでビューは絞り直さない。入力中の行が急に消えないので、このままにしている）
    /// </summary>
    private bool Matches(object item)
    {
        if (item is not ItemRowViewModel row) return false;
        if (FilterError is not null) return true;   // 式が読めない間は、文字では絞らない

        if (_expression is not null)
        {
            // 式は読めても、行によっては実行時に失敗することがある（null の値に .Contains( など）。その行は合わないことにする
            try { return _expression(row); }
            catch (Exception e) when (e is NullReferenceException or InvalidCastException or FormatException) { return false; }
        }

        var text = FilterText?.Trim() ?? "";
        return text.Length == 0
               || row.Name.Contains(text, StringComparison.OrdinalIgnoreCase)
               || row.Notes.Contains(text, StringComparison.OrdinalIgnoreCase);
    }

    private void RefreshFilter()
    {
        _view.Refresh();
        OnPropertyChanged(nameof(FilterSummary));
    }

    [RelayCommand]
    private void ClearFilter() => FilterText = "";

    // ===== 絞り込みのプリセット（▾ ボタンのメニュー。設定の ItemFilters に保存する） =====

    /// <summary>保存してあるプリセット（メニューを開くたびに読むので、変更の通知は要らない）</summary>
    public IReadOnlyList<ItemFilterPreset> FilterPresets => _settings.Current.ItemFilters;

    /// <summary>プリセットを選ぶ → その文字を絞り込み欄に入れる</summary>
    [RelayCommand]
    private void ApplyPreset(ItemFilterPreset preset) => FilterText = preset.Expression;

    /// <summary>今の絞り込みの文字を、名前を付けて保存する（同じ名前があれば、確かめてから上書き）</summary>
    [RelayCommand(CanExecute = nameof(CanSavePreset))]
    private void SavePreset()
    {
        var expression = FilterText?.Trim() ?? "";
        var name = _dialogs.Prompt("Preset name", expression)?.Trim();
        if (string.IsNullOrEmpty(name)) return;

        var exists = FilterPresets.Any(p => p.Name == name);
        if (exists && !_dialogs.Confirm($"A preset named \"{name}\" already exists. Overwrite it?")) return;

        _settings.Edit("ItemFilters", s =>
        {
            s.ItemFilters.RemoveAll(p => p.Name == name);
            s.ItemFilters.Add(new ItemFilterPreset { Name = name, Expression = expression });
        }, this, merge: false);
    }

    // 読めない式は保存しない（選んでも絞り込めないため）
    private bool CanSavePreset() => !string.IsNullOrWhiteSpace(FilterText) && FilterError is null;

    partial void OnFilterErrorChanged(string? value) => SavePresetCommand.NotifyCanExecuteChanged();

    /// <summary>プリセットを消す（元に戻すで戻せるので、確かめない）</summary>
    [RelayCommand]
    private void DeletePreset(ItemFilterPreset preset) =>
        _settings.Edit("ItemFilters", s => s.ItemFilters.RemoveAll(p => p.Name == preset.Name), this, merge: false);

    /// <summary>表の上に出す「◯件（新規 ◯ / 編集 ◯ / 削除 ◯）」</summary>
    public string Summary
    {
        get
        {
            var changes = new List<string>();
            var added = Items.Count(i => i.IsNew);
            var modified = Items.Count(i => i.IsModified);
            var removed = _savedIds.Count(id => Items.All(i => i.Id != id));
            if (added > 0) changes.Add($"新規 {added}");
            if (modified > 0) changes.Add($"編集 {modified}");
            if (removed > 0) changes.Add($"削除 {removed}");
            return changes.Count > 0
                ? $"{Items.Count} 件（未保存：{string.Join(" / ", changes)}）"
                : $"{Items.Count} 件";
        }
    }

    /// <summary>追加：選ばれた種類で1行追加する。名前は「種類名 + 連番」</summary>
    [RelayCommand]
    private void Add(ItemType type)
    {
        var number = Items.Count(i => i.Type == type) + 1;
        var row = CreateRow(new ItemData
        {
            TypeName = type.Name,
            Category = type.Category,
            Name = $"{type.Name} {number}",
        }, type);
        row.SetSaved(null);   // 保存したことがない行

        // 絞り込みに合わない行を足すと、足したのに見えなくなるので、絞り込みを外してから足す
        if (!Matches(row)) ClearFilter();
        Items.Add(row);
        SelectedItem = row;
        Write(row.Id.ToString(), merge: false);
    }

    /// <summary>削除：その行を消す（行の「削除」ボタンから、行そのものが渡される）</summary>
    [RelayCommand]
    private void Remove(ItemRowViewModel row)
    {
        if (Items.Remove(row)) Write(row.Id.ToString(), merge: false);
    }

    /// <summary>元に戻す / やり直し（設定ペインのものと同じ。設定と一覧の変更をまとめて1つの履歴で戻す）</summary>
    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo() => _settings.Undo();
    private bool CanUndo() => _settings.CanUndo;

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo() => _settings.Redo();
    private bool CanRedo() => _settings.CanRedo;

    /// <summary>設定（Current.Items）から表を作り直す。選んでいた行は、残っていれば選び直す</summary>
    private void Load()
    {
        // 行は値を入れてから Edited をつなぐので、ここで Write は呼ばれない
        var selectedId = SelectedItem?.Id;
        Items.Clear();
        foreach (var data in _settings.Current.Items)
            Items.Add(CreateRow(data, FindType(data)));
        RefreshSaved();
        SelectedItem = Items.FirstOrDefault(i => i.Id == selectedId);
    }

    /// <summary>各行に「保存した時の値」を渡し直す（「新」「●」の印と件数の表示が更新される）</summary>
    private void RefreshSaved()
    {
        var saved = _settings.GetSaved().Items.DistinctBy(i => i.Id).ToDictionary(i => i.Id);
        _savedIds = saved.Keys.ToHashSet();
        foreach (var row in Items)
            row.SetSaved(saved.GetValueOrDefault(row.Id));
        OnPropertyChanged(nameof(Summary));
    }

    /// <summary>
    /// 表の全行を設定に書き写し、「未保存の変更」を更新する。書き写す前の状態を Undo 用に記録する。
    /// 同じ行の同じ項目を続けて変えた場合（文字入力など）は、1回分の Undo にまとまる。
    /// </summary>
    /// <param name="path">
    /// "Items" の下の、変わった場所。行の追加・削除は "{id}"、編集は "{id}.{プロパティ名}"。
    /// 書き写すのは全行だが、key では行を名指しして、Changed を受ける側がどの行が変わったか分かるようにする。
    /// </param>
    /// <param name="merge">続けての変更と1回分の Undo にまとめてよいか（行の追加・削除は false）</param>
    private void Write(string path, bool merge = true)
    {
        _settings.Edit("Items." + path, s => s.Items = Items.Select(i => i.ToData()).ToList(), this, merge);
        OnPropertyChanged(nameof(Summary));
    }

    private ItemRowViewModel CreateRow(ItemData data, ItemType type)
    {
        var row = new ItemRowViewModel(type, data);
        row.Edited += (_, key) => Write($"{row.Id}.{key}");
        return row;
    }

    // ===== 表の貼り付け（Ctrl+V）・下へコピー（Ctrl+D）。Controls/DataGridClipboard から呼ばれる =====
    // 列の名前は表の列の SortMemberPath（Name / Notes / Enabled）

    string IGridCellEditor.GetCellText(object item, string column) => item is not ItemRowViewModel row ? "" : column switch
    {
        nameof(ItemRowViewModel.Name) => row.Name,
        nameof(ItemRowViewModel.Notes) => row.Notes,
        nameof(ItemRowViewModel.Enabled) => row.Enabled.ToString(),
        _ => "",
    };

    /// <summary>
    /// 複数のセルをまとめて書き換える。行のプロパティを変えると、いつもどおり行ごとに Write されるが、
    /// BeginBatch で囲んでいるので、全部で元に戻す1回分になる。
    /// 有効の列で true/false（1/0）として読めない値は飛ばす
    /// </summary>
    void IGridCellEditor.SetCellTexts(IReadOnlyList<GridCellEdit> edits)
    {
        using (_settings.BeginBatch())
        {
            foreach (var edit in edits)
            {
                if (edit.Item is not ItemRowViewModel row) continue;
                switch (edit.Column)
                {
                    case nameof(ItemRowViewModel.Name):
                        row.Name = edit.Text;   // 同じ値なら OnNameChanged が呼ばれないので、Write もされない
                        break;
                    case nameof(ItemRowViewModel.Notes):
                        row.Notes = edit.Text;
                        break;
                    case nameof(ItemRowViewModel.Enabled) when TryParseBool(edit.Text, out var enabled):
                        row.Enabled = enabled;
                        break;
                }
            }
        }
    }

    private static bool TryParseBool(string text, out bool value)
    {
        text = text.Trim();
        if (bool.TryParse(text, out value)) return true;
        value = text == "1";
        return text is "1" or "0";
    }

    /// <summary>保存されていた種類名から ItemType を探す（一覧から消した種類なら、保存されていた名前のまま作る）</summary>
    private static ItemType FindType(ItemData data) =>
        AllItemTypes.FirstOrDefault(t => t.Name == data.TypeName) ?? new ItemType(data.TypeName, data.Category);

    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (ItemRowViewModel row in e.NewItems ?? Array.Empty<object>())
            row.PropertyChanged += OnRowPropertyChanged;
        foreach (ItemRowViewModel row in e.OldItems ?? Array.Empty<object>())
            row.PropertyChanged -= OnRowPropertyChanged;
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(FilterSummary));
    }

    private void OnRowPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ItemRowViewModel.Status))
            OnPropertyChanged(nameof(Summary));
    }

    private static readonly ItemType[] AllItemTypes =
    {
        new("温度センサ", "センサ"),   new("湿度センサ", "センサ"),   new("圧力センサ", "センサ"),
        new("照度センサ", "センサ"),   new("加速度センサ", "センサ"), new("流量センサ", "センサ"),
        new("モーター", "アクチュエータ"), new("ソレノイド", "アクチュエータ"), new("ヒーター", "アクチュエータ"),
        new("ファン", "アクチュエータ"),   new("バルブ", "アクチュエータ"),
        new("カメラ", "入力"),         new("バーコードリーダ", "入力"), new("スイッチ", "入力"),
        new("表示灯", "出力"),         new("ブザー", "出力"),         new("ディスプレイ", "出力"),
        new("PLC", "制御"),            new("タイマー", "制御"),       new("カウンタ", "制御"),
        new("シリアル通信", "通信"),   new("TCP 接続", "通信"),       new("MQTT", "通信"),
        new("ログ出力", "その他"),     new("メモ", "その他"),
    };
}
