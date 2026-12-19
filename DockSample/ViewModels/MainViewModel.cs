using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace DockSample.ViewModels;

public partial class MainViewModel : ObservableObject
{
    /// <param name="panes">DI に PaneViewModel として登録したものが全部（登録順で）入ってくる</param>
    public MainViewModel(IEnumerable<PaneViewModel> panes)
    {
        // ペインは最初から全部登録しておき、表示/非表示は IsVisible で切り替える。
        // （コレクションから消さないので、AvalonDock が隠す直前の位置を覚えていられる）
        Panes = new ObservableCollection<PaneViewModel>(panes);

        // どこかのペインのエラーが変わったら、エラー一覧を作り直す
        foreach (var pane in Panes)
            pane.PropertyChanged += OnPanePropertyChanged;

        RefreshErrors();   // 起動時点でのエラー（未入力の必須項目など）
    }

    /// <summary>上部のトグルボタン と DockingManager.AnchorablesSource の両方のバインド先</summary>
    public ObservableCollection<PaneViewModel> Panes { get; }

    // ===== エラー一覧（右から出てくるパネル） =====

    /// <summary>全ペインのエラー</summary>
    public ObservableCollection<ErrorItem> Errors { get; } = [];

    public int ErrorCount => Errors.Count;

    /// <summary>エラー一覧のパネルを出しているか（上部の「エラー」ボタンと双方向）</summary>
    [ObservableProperty] private bool _isErrorPanelOpen;

    private void OnPanePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PaneViewModel.HasErrors))
            RefreshErrors();
    }

    /// <summary>
    /// エラー一覧を作り直す。
    /// ・今までに無かったエラーが出てきたら、パネルを開く（閉じていても出てくる）
    /// ・エラーが全部なくなったら、パネルを閉じる
    /// </summary>
    private void RefreshErrors()
    {
        var latest = Panes.SelectMany(p => p.GetErrorItems()).ToList();
        var hasNew = latest.Any(e => !Errors.Any(old => old.Key == e.Key));

        Errors.Clear();
        foreach (var error in latest) Errors.Add(error);
        OnPropertyChanged(nameof(ErrorCount));

        if (hasNew) IsErrorPanelOpen = true;
        else if (Errors.Count == 0) IsErrorPanelOpen = false;
    }

    /// <summary>エラーの行をクリック：その場所（ペイン・ページ）を開く</summary>
    [RelayCommand]
    private void GoToError(ErrorItem? error) => error?.Navigate?.Invoke();

    [RelayCommand]
    private void CloseErrorPanel() => IsErrorPanelOpen = false;
}
