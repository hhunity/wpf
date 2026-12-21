using System.Collections;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace DockSample.ViewModels;

/// <summary>プロパティ1つ分のエラー・警告（<see cref="ValidatingObject"/> が持つ）</summary>
/// <param name="PropertyName">どのプロパティのものか。エラー一覧からは、ここにバインドしている入力欄へ飛ぶ</param>
/// <param name="Label">エラー一覧に出す場所（例：名前）。省略時はプロパティ名</param>
/// <param name="Message">入力欄の下とエラー一覧に出す文</param>
/// <param name="Severity">エラーは保存を止めて印を出す。警告は一覧に出るだけ</param>
public sealed record FieldIssue(string PropertyName, string Label, string Message, IssueSeverity Severity);

/// <summary>
/// 入力エラーを出す ViewModel（ペインと設定のページ）の基底。
///
/// エラーは <see cref="SetError"/> で入れた1か所だけに持ち、入力欄の赤枠（INotifyDataErrorInfo）・
/// エラー一覧・ボタンやタブの印は、どれもそこから作る。
/// ObservableValidator を使わないのは、PaneViewModel と両方は継承できない、警告がない、
/// 検証属性以外のエラー（名前の重なり、ほかのデータを見るルール）を足す方法がない、のため。
/// </summary>
public abstract class ValidatingObject : ObservableObject, INotifyDataErrorInfo
{
    private readonly Dictionary<string, FieldIssue> _issues = new();

    public event EventHandler<DataErrorsChangedEventArgs>? ErrorsChanged;

    /// <summary>今のエラーと警告（プロパティごとに1件）</summary>
    public IReadOnlyCollection<FieldIssue> Issues => _issues.Values;

    /// <summary>
    /// エラーがあるか（警告は数えない）。印はこれを見て出し、エラー一覧はこの PropertyChanged を合図に作り直す。
    /// virtual なのは、エラー一覧ペインがほかのペインのエラーで自分のボタンに印を出すため。
    /// </summary>
    public virtual bool HasErrors => HasOwnErrors;

    private bool HasOwnErrors => _issues.Values.Any(i => i.Severity == IssueSeverity.Error);

    // 明示的に実装する。印のために HasErrors を override しても、WPF に「入力が不正」と伝わらないように
    bool INotifyDataErrorInfo.HasErrors => HasOwnErrors;

    /// <summary>赤枠に出すメッセージ。警告は入れない（不正な入力に見えないように）</summary>
    /// <remarks>
    /// 名前が null・空のときは何も返さない。WPF はこれを「オブジェクト全体のエラー」として聞き、
    /// そのオブジェクトへの全バインドに赤枠を付けるので、ペインの枠やタブまで赤くなってしまう。
    /// </remarks>
    public IEnumerable GetErrors(string? propertyName) =>
        _issues.Values
            .Where(i => i.Severity == IssueSeverity.Error && !string.IsNullOrEmpty(propertyName) && i.PropertyName == propertyName)
            .Select(i => i.Message)
            .ToList();

    /// <summary>
    /// プロパティのエラーを入れる（message が null なら消す）。OnXxxChanged から、ルールをコードで書いて呼ぶ。
    /// 1つのプロパティにつき1件で、新しいメッセージで置き換わる。
    /// </summary>
    /// <param name="propertyName">入力欄がバインドしているプロパティ。エラー一覧からはその入力欄へ飛ぶ</param>
    /// <param name="message">メッセージ。値に問題がなければ null</param>
    /// <param name="label">エラー一覧に出す場所。省略時はプロパティ名</param>
    /// <param name="severity">エラー（省略時）か警告</param>
    protected void SetError(string propertyName, string? message, string? label = null, IssueSeverity severity = IssueSeverity.Error)
    {
        var issue = message is null ? null : new FieldIssue(propertyName, label ?? propertyName, message, severity);
        _issues.TryGetValue(propertyName, out var old);
        if (old == issue) return;   // 変わらないなら何もしない（打つたびにエラー一覧を作り直さないように）

        if (issue is null) _issues.Remove(propertyName);
        else _issues[propertyName] = issue;

        ErrorsChanged?.Invoke(this, new DataErrorsChangedEventArgs(propertyName));
        // HasErrors の値が同じでも出す。エラー一覧はこの通知を合図に作り直すため
        OnPropertyChanged(nameof(HasErrors));
    }

    /// <summary>そのプロパティに今エラーがあるか（エラーの値を設定に書かないようにするときなど）</summary>
    protected bool HasError(string propertyName) =>
        _issues.TryGetValue(propertyName, out var issue) && issue.Severity == IssueSeverity.Error;
}
