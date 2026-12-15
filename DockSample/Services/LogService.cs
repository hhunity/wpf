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

/// <summary>NLog のログを、画面（出力ペイン）に渡すターゲット。App の起動時に NLog の設定に足す</summary>
public sealed class ViewLogTarget : TargetWithLayout
{
    private readonly Action<LogEntry> _sink;

    /// <param name="sink">ログ1件ごとに呼ばれる（ログを書いたスレッドから呼ばれる）</param>
    public ViewLogTarget(Action<LogEntry> sink)
    {
        _sink = sink;
        Name = "view";
        Layout = "${message}${onexception:inner= (${exception:format=message})}";   // 例外があればメッセージを後ろに付ける
    }

    protected override void Write(LogEventInfo logEvent) =>
        _sink(new LogEntry(logEvent.TimeStamp, logEvent.Level, logEvent.LoggerName ?? "", RenderLogEvent(Layout, logEvent)));
}
