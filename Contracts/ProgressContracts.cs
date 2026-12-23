using System.Text.Json.Serialization;

namespace DockSample.Contracts;

// JSON では数字ではなく名前で送る（Swagger の画面やログで読みやすくするため。REST と SignalR の両方に効く）
[JsonConverter(typeof(JsonStringEnumConverter<ProgressLevel>))]
public enum ProgressLevel
{
    Info,
    Warning,
    Error,
}

/// <summary>サーバーから流れてくる進捗のログ1行</summary>
/// <param name="Time">サーバーで起きた時刻</param>
/// <param name="Level">重さ</param>
/// <param name="Message">内容</param>
/// <param name="Percent">進み具合（0〜100）。分からないときは null</param>
public record ProgressLog(DateTimeOffset Time, ProgressLevel Level, string Message, int? Percent = null);

/// <summary>
/// SignalR でサーバーからアプリに呼ぶメソッド。サーバーは Hub&lt;IProgressClient&gt; で型付きで呼び、
/// アプリは nameof(IProgressClient.ReceiveProgress) で受け取る（メソッド名の打ち間違いを防ぐため、両側でこれを使う）
/// </summary>
public interface IProgressClient
{
    Task ReceiveProgress(ProgressLog log);
}
