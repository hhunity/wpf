using System.IO;
using System.Runtime.CompilerServices;
using NLog;
using NLog.Targets;

namespace DockSample.Services;

/// <summary>
/// ログを書く。中身は NLog（どこに出すかは NLog の設定で決まる。出力ペインには ViewLogTarget 経由で出る）。
/// NLog の Logger を直接使ってもよい（LogManager.GetCurrentClassLogger()）。どちらも同じところに出る
/// </summary>
public interface ILogService
{
    /// <param name="level">省略時は Info</param>
    /// <param name="source">呼び出し元のファイル（自動で入る）。ファイル名がロガー名になる（出力ペインの「ロガー」列）</param>
    void Write(string message, LogLevel? level = null, [CallerFilePath] string source = "");
}

public class LogService : ILogService
{
    public void Write(string message, LogLevel? level = null, [CallerFilePath] string source = "") =>
        LogManager.GetLogger(Path.GetFileNameWithoutExtension(source)).Log(level ?? LogLevel.Info, message);
}

/// <summary>出力ペインに出すログ1件</summary>
public sealed record LogEntry(DateTime Time, LogLevel Level, string Logger, string Message)
{
    public override string ToString() => $"{Time:HH:mm:ss.fff} [{Level}] {Logger}: {Message}";
}

/// <summary>
/// NLog のログを、画面（出力ペイン）に渡すターゲット。nlog.config では xsi:type="View" で使う。
/// nlog.config から作られる（引数なしのコンストラクター）ので、渡し先（Sink）は起動時に App があとから入れる
/// </summary>
[Target("View")]
public sealed class ViewLogTarget : TargetWithLayout
{
    /// <summary>nlog.config でこのターゲットに付ける名前（name="view"）。App はこの名前で探して Sink を入れる</summary>
    public const string DefaultName = "view";

    /// <summary>maxCount を書かなかったときの、出力ペインにためておく件数</summary>
    public const int DefaultMaxCount = 5000;

    /// <summary>出力ペインにためておく件数の上限（nlog.config の maxCount="10000" のように書く。超えたら古いものから捨てる）</summary>
    public int MaxCount { get; set; } = DefaultMaxCount;

    /// <summary>ログ1件ごとに呼ばれる（ログを書いたスレッドから）。入るまでのログは画面には出ない</summary>
    public Action<LogEntry>? Sink { get; set; }

    public ViewLogTarget()
    {
        Layout = "${message}${onexception:inner= (${exception:format=message})}";   // 例外があればメッセージを後ろに付ける
    }

    protected override void Write(LogEventInfo logEvent) =>
        Sink?.Invoke(new LogEntry(logEvent.TimeStamp, logEvent.Level, logEvent.LoggerName ?? "", RenderLogEvent(Layout, logEvent)));
}
