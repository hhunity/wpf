namespace DockSample.ViewModels;

/// <summary>エラー一覧の行の種類（並び順もこの順：エラーが上）</summary>
public enum IssueSeverity
{
    /// <summary>直さないといけない（保存できないなど）</summary>
    Error,
    /// <summary>直さなくても進めるが、気を付けたほうがよい</summary>
    Warning,
}

/// <summary>
/// エラー一覧ペインの1行分。
/// </summary>
/// <param name="Source">どのペインか（ペインのタイトル。例：設定）</param>
/// <param name="Location">ペインの中のどこか（例：全般。無ければ空）</param>
/// <param name="Message">エラーの内容</param>
/// <param name="Navigate">クリックされたときにその場所（ペイン・タブ）を開く処理（無ければ何もしない）</param>
/// <param name="Owner">エラーのプロパティを持っている ViewModel（入力欄にフォーカスを移すときの目印）</param>
/// <param name="PropertyName">エラーのプロパティ名（例：UserName）。この名前にバインドしている入力欄にフォーカスを移す</param>
/// <param name="Severity">種類（エラー / 警告）。省略時はエラー</param>
public sealed record ErrorItem(
    string Source, string Location, string Message,
    Action? Navigate = null, object? Owner = null, string? PropertyName = null,
    IssueSeverity Severity = IssueSeverity.Error)
{
    /// <summary>表の「種類」列の文字</summary>
    public string SeverityText => Severity == IssueSeverity.Warning ? "警告" : "エラー";

    /// <summary>「設定 › 全般」のような場所の表示</summary>
    public string Place => string.IsNullOrEmpty(Location) ? Source : $"{Source} › {Location}";

    /// <summary>同じエラーかどうかの比較用（Navigate は毎回作り直すので比べない）</summary>
    public (IssueSeverity, string, string, string) Key => (Severity, Source, Location, Message);
}

/// <summary>
/// 「この ViewModel のこのプロパティにバインドしている入力欄にフォーカスを移して」という頼み。
/// ViewModel は画面の部品を知らないので、メッセージで View（MainWindow）に頼む
/// </summary>
public sealed record FocusFieldMessage(object Owner, string PropertyName);
