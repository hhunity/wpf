using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;

namespace DockSample.ViewModels;

/// <summary>
/// エラー一覧ペイン（下。VS の「エラー一覧」、VS Code の「問題」と同じ役割）。
/// ほかの全ペインのエラー（PaneViewModel.GetErrorItems）を集めて表にする。
///
/// ・各ペインの HasErrors の PropertyChanged を合図に作り直す
/// ・行をクリックすると、そのペイン・タブを開いて、エラーの入力欄にフォーカスを移す
/// ・エラーと警告の2種類（ErrorItem.Severity）。エラーが上に並ぶ
/// ・今までに無かったエラーが出たら、このペインを表示してタブを前に出す（AutoShow が ON のとき。警告では開かない）。
///   入力中のフォーカスは奪わない（IsActive にはしない）
/// ・エラーがあるあいだは、上部のボタンに印と件数が出る
/// </summary>
public partial class ErrorListViewModel : PaneViewModel
{
    private readonly List<PaneViewModel> _watched = [];
    private readonly IMessenger _messenger;

    public ErrorListViewModel(IMessenger messenger) : base("Tool_ErrorList", "エラー一覧", DockLocation.Bottom)
    {
        _messenger = messenger;
    }

    /// <summary>全ペインのエラーと警告（エラーが上）</summary>
    public ObservableCollection<ErrorItem> Errors { get; } = [];

    public int ErrorCount => Errors.Count(e => e.Severity == IssueSeverity.Error);
    public int WarningCount => Errors.Count(e => e.Severity == IssueSeverity.Warning);

    /// <summary>エラーがあれば、このペインの上部ボタンにも印を出す（警告だけなら出さない）</summary>
    public override bool HasErrors => ErrorCount > 0;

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
        // エラーを上、警告を下に（同じ種類の中はペインの並び順のまま）
        var latest = _watched.SelectMany(p => p.GetErrorItems()).OrderBy(e => e.Severity).ToList();
        var hasNewError = latest.Any(e => e.Severity == IssueSeverity.Error && !Errors.Any(old => old.Key == e.Key));

        Errors.Clear();
        foreach (var error in latest) Errors.Add(error);

        OnPropertyChanged(nameof(ErrorCount));
        OnPropertyChanged(nameof(WarningCount));
        OnPropertyChanged(nameof(HasErrors));

        var (errors, warnings) = (ErrorCount, WarningCount);
        Title = errors + warnings == 0 ? "エラー一覧" : $"エラー一覧 - エラー {errors} 件 / 警告 {warnings} 件";
        ButtonText = (errors, warnings) switch
        {
            (0, 0) => "エラー一覧",
            (_, 0) => $"エラー一覧 ({errors})",
            (0, _) => $"エラー一覧 (警告 {warnings})",
            _      => $"エラー一覧 ({errors}・警告 {warnings})",
        };

        if (reveal && hasNewError)
        {
            // 表示してタブを前に出すだけ。IsActive にすると、入力中の欄からフォーカスを奪ってしまう
            IsVisible = true;
            IsSelected = true;
        }
    }

    /// <summary>
    /// 行をクリック・Enter：その場所へ飛ぶ。
    /// ① ペイン・タブを開く（ErrorItem.Navigate）
    /// ② そのプロパティにバインドしている入力欄にフォーカスを移す（View の MainWindow にメッセージで頼む）
    /// </summary>
    [RelayCommand]
    private void GoToError(ErrorItem? error)
    {
        if (error is null) return;
        error.Navigate?.Invoke();
        if (error.Owner is { } owner && !string.IsNullOrEmpty(error.PropertyName))
            _messenger.Send(new FocusFieldMessage(owner, error.PropertyName));
    }
}
