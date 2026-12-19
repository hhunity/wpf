using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace DockSample.ViewModels;

/// <summary>
/// エラー一覧ペイン（下。VS の「エラー一覧」、VS Code の「問題」と同じ役割）。
/// ほかの全ペインのエラー（PaneViewModel.GetErrorItems）を集めて表にする。
///
/// ・各ペインの HasErrors の PropertyChanged を合図に作り直す
/// ・今までに無かったエラーが出たら、このペインを表示してタブを前に出す（AutoShow が ON のとき）。
///   入力中のフォーカスは奪わない（IsActive にはしない）
/// ・エラーがあるあいだは、上部のボタンに印と件数が出る
/// </summary>
public partial class ErrorListViewModel : PaneViewModel
{
    private readonly List<PaneViewModel> _watched = [];

    public ErrorListViewModel() : base("Tool_ErrorList", "エラー一覧", DockLocation.Bottom) { }

    /// <summary>全ペインのエラー</summary>
    public ObservableCollection<ErrorItem> Errors { get; } = [];

    public int ErrorCount => Errors.Count;

    /// <summary>エラーがあれば、このペインの上部ボタンにも印を出す</summary>
    public override bool HasErrors => Errors.Count > 0;

    /// <summary>新しいエラーが出たら自動でこのペインを開くか</summary>
    [ObservableProperty] private bool _autoShow = true;

    /// <summary>
    /// 見張るペインを渡す（MainViewModel が全ペインを持っているので、そこから呼ぶ）。
    /// コンストラクタで全ペインを受け取ると、自分自身も PaneViewModel なので DI がぐるぐる回ってしまう
    /// </summary>
    public void Watch(IEnumerable<PaneViewModel> panes)
    {
        foreach (var pane in panes)
        {
            if (ReferenceEquals(pane, this)) continue;
            _watched.Add(pane);
            pane.PropertyChanged += OnPanePropertyChanged;
        }

        // 起動時点のエラー（未入力の必須項目など）。起動直後は勝手に開かない（上部ボタンの印で分かる）
        Refresh(reveal: false);
    }

    private void OnPanePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(HasErrors))
            Refresh(reveal: AutoShow);
    }

    private void Refresh(bool reveal)
    {
        var latest = _watched.SelectMany(p => p.GetErrorItems()).ToList();
        var hasNew = latest.Any(e => !Errors.Any(old => old.Key == e.Key));

        Errors.Clear();
        foreach (var error in latest) Errors.Add(error);

        OnPropertyChanged(nameof(ErrorCount));
        OnPropertyChanged(nameof(HasErrors));
        Title = Errors.Count > 0 ? $"エラー一覧 - {Errors.Count} 件" : "エラー一覧";
        ButtonText = Errors.Count > 0 ? $"エラー一覧 ({Errors.Count})" : "エラー一覧";

        if (reveal && hasNew)
        {
            // 表示してタブを前に出すだけ。IsActive にすると、入力中の欄からフォーカスを奪ってしまう
            IsVisible = true;
            IsSelected = true;
        }
    }

    /// <summary>行をダブルクリック・Enter：その場所（ペイン・ページ）を開く</summary>
    [RelayCommand]
    private void GoToError(ErrorItem? error) => error?.Navigate?.Invoke();
}
