using CommunityToolkit.Mvvm.ComponentModel;

namespace DockSample.ViewModels;

/// <summary>初めて表示するときにドッキングする場所</summary>
public enum DockLocation { Left, Right, Bottom, Document }

/// <summary>
/// ドッキングペインの共通基底クラス。
/// ドキュメントもツールも同じ仕組み（AvalonDock の Anchorable）で表示し、
/// IsVisible で表示/非表示を切り替える。
/// Errors are reported with SetError (ValidatingObject); the red frame, the error list and the button badge follow from it.
/// </summary>
public abstract partial class PaneViewModel : ValidatingObject
{
    /// <param name="title">タブ・タイトルバー・フローティングウィンドウに表示する名前</param>
    /// <param name="buttonText">上部のトグルボタンに表示する名前（省略時は title と同じ）</param>
    protected PaneViewModel(string contentId, string title, DockLocation location, string? buttonText = null)
    {
        ContentId = contentId;
        Title = title;
        ButtonText = buttonText ?? title;
        PreferredLocation = location;
    }

    /// <summary>レイアウト保存/復元時に ViewModel を特定するためのID（固定値にすること）</summary>
    public string ContentId { get; }

    public DockLocation PreferredLocation { get; }

    /// <summary>タブ・タイトルバー・フローティングウィンドウのタイトル</summary>
    [ObservableProperty] private string _title;

    /// <summary>上部のトグルボタンの表示</summary>
    [ObservableProperty] private string _buttonText;
    [ObservableProperty] private bool _isSelected;
    [ObservableProperty] private bool _isActive;

    /// <summary>
    /// What this pane shows in the error list. By default every SetError issue, clicking it opens this pane.
    /// Override only to change where a click goes or how the location reads. An override must still raise
    /// OnPropertyChanged(nameof(HasErrors)) when its content changes: the error list rebuilds on that.
    /// </summary>
    public virtual IEnumerable<ErrorItem> GetErrorItems() =>
        Issues.Select(i => new ErrorItem(Title, i.Label, i.Message, Show, this, i.PropertyName, i.Severity));

    /// <summary>このペインを表示して前面に出す（エラー一覧から飛ぶときなど）</summary>
    public void Show()
    {
        IsVisible = true;
        IsSelected = true;
        IsActive = true;
    }

    /// <summary>表示中かどうか（ToggleButton と ×ボタンの両方から変わる）</summary>
    [ObservableProperty] private bool _isVisible;

    partial void OnIsVisibleChanged(bool value)
    {
        if (value) IsSelected = true;   // 表示したらそのタブを前面に
    }
}
