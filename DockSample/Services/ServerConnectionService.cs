using System.Net.Http;
using System.Net.Http.Json;
using DockSample.Contracts;
using Microsoft.AspNetCore.SignalR.Client;
using NLog;

namespace DockSample.Services;

public enum ServerConnectionState
{
    Disconnected,
    Connecting,
    Connected,
    /// <summary>SignalR が切れて、自動でつなぎ直している間</summary>
    Reconnecting,
}

/// <summary>
/// サーバーへの接続・切断と、サーバーから流れてくる進捗のログの受け取り（ログは出力ペインに出す）。
/// つなぐサーバーは1台だけ。接続している状態は、SignalR のつながりで決まる（REST は頼むたびにつなぐだけなので）
/// </summary>
public interface IServerConnectionService
{
    ServerConnectionState State { get; }

    /// <summary>つながっているサーバーの名前。つながっていなければ null</summary>
    string? ServerName { get; }

    /// <summary>State・ServerName が変わった（画面のスレッドで呼ばれる）</summary>
    event EventHandler? StateChanged;

    /// <summary>接続する。失敗したら ServerConnectionException（メッセージはそのまま画面に出せる）</summary>
    Task ConnectAsync(string baseUrl);

    Task DisconnectAsync();
}

/// <summary>接続に失敗した。Message は画面に出す文言</summary>
public class ServerConnectionException(string message, Exception? inner = null) : Exception(message, inner);

public class ServerConnectionService : IServerConnectionService
{
    /// <summary>出力ペインの「ロガー」列に出す名前</summary>
    private const string LoggerName = "Server";

    private readonly ILogService _log;

    // 作られたスレッド（画面のスレッド。DI で起動時に作られる）。SignalR のイベントは別のスレッドから来るので、
    // State の変更と StateChanged はここに戻してから行う（ViewModel でスレッドを気にしなくてよいように）
    private readonly SynchronizationContext? _ui = SynchronizationContext.Current;

    private HubConnection? _hub;
    private HttpClient? _http;
    private Guid? _sessionId;

    public ServerConnectionService(ILogService log)
    {
        _log = log;
    }

    public ServerConnectionState State { get; private set; }

    public string? ServerName { get; private set; }

    public event EventHandler? StateChanged;

    public async Task ConnectAsync(string baseUrl)
    {
        if (State != ServerConnectionState.Disconnected) return;
        if (!Uri.TryCreate(baseUrl.Trim(), UriKind.Absolute, out var uri))
            throw new ServerConnectionException($"The server URL is not valid: {baseUrl}");

        SetState(ServerConnectionState.Connecting);
        try
        {
            // 接続に時間がかかっても固まって見えないよう、待ち時間は短めにする（既定は 100 秒）
            _http = new HttpClient(new HttpClientHandler { UseProxy = !uri.IsLoopback })
            {
                BaseAddress = uri,
                Timeout = TimeSpan.FromSeconds(30),
            };
            _hub = CreateHub(uri);

            // 先に SignalR につなぐ（接続の途中から進捗が流れてくるので、REST で接続する前に受け取れるようにしておく）
            await _hub.StartAsync();
            await RequestSessionAsync();
            SetState(ServerConnectionState.Connected);
        }
        catch (Exception e)
        {
            await CloseAsync();
            SetState(ServerConnectionState.Disconnected);
            var error = e switch
            {
                ServerConnectionException => e,
                // 届かなかった理由（接続を拒否された・名前が引けない・証明書・時間切れなど）は InnerException の奥にあるので、並べて出す
                HttpRequestException or TaskCanceledException =>
                    new ServerConnectionException($"Could not reach the server at {uri}.\nReason: {Describe(e)}", e),
                _ => new ServerConnectionException($"Failed to connect to {uri}.\nReason: {Describe(e)}", e),
            };
            Write(error.Message.Replace("\n", " "), LogLevel.Error);   // 出力ペインにも残す（ダイアログを閉じたあとでも見られるように）
            throw error;
        }
    }

    /// <summary>例外と、その InnerException のメッセージを順に並べる（同じ文言は1回だけ）</summary>
    private static string Describe(Exception e)
    {
        var seen = new HashSet<string>();
        var parts = new List<string>();
        for (var current = e; current is not null; current = current.InnerException)
        {
            var message = current is TaskCanceledException ? "The request timed out." : current.Message;
            if (seen.Add(message)) parts.Add($"{message} ({current.GetType().Name})");
        }
        return string.Join(" -> ", parts);
    }

    public async Task DisconnectAsync()
    {
        if (State == ServerConnectionState.Disconnected) return;

        // サーバーに切断を伝える。届かなくても（サーバーが止まっているなど）、こちらは切断した状態にする
        if (_sessionId is { } id && _http is not null)
        {
            try
            {
                await _http.PostAsJsonAsync(ApiRoutes.Disconnect, new DisconnectRequest(id));
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
            {
                Write($"Could not tell the server to disconnect: {e.Message}", LogLevel.Warn);
            }
        }

        await CloseAsync();
        SetState(ServerConnectionState.Disconnected);
    }

    // .NET の HttpClient と SignalR は Windows のプロキシの設定を使う。ブラウザと違い、127.0.0.1 などを自動ではプロキシの外にしないので、
    // 会社のプロキシがあると、同じ PC のサーバーへの接続までプロキシに送られ、403 などで断られる。
    // そのため、つなぐ先が自分の PC（localhost・127.0.0.1・::1）のときだけ、プロキシを使わない
    private HubConnection CreateHub(Uri baseUri)
    {
        var hub = new HubConnectionBuilder()
            .WithUrl(new Uri(baseUri, ApiRoutes.ProgressHub), options =>
            {
                // 同じ PC のサーバーには、プロキシを通さない（REST の HttpClient と同じ理由。CreateHub の上のコメント）
                if (baseUri.IsLoopback)
                {
                    options.HttpMessageHandlerFactory = handler =>
                    {
                        if (handler is HttpClientHandler h) h.UseProxy = false;
                        return handler;
                    };
                    options.WebSocketConfiguration = ws => ws.Proxy = null;
                }
            })
            .WithAutomaticReconnect()
            .Build();

        // 進捗のログは、出力ペインに出す（NLog を通すので、ファイルのログにも残る）
        hub.On<ProgressLog>(nameof(IProgressClient.ReceiveProgress), log =>
            Write(log.Percent is { } p ? $"{log.Message} ({p}%)" : log.Message, ToLogLevel(log.Level)));

        // 前の接続の hub から遅れて来たイベントは無視する（切断・つなぎ直しのあとで、今の接続を壊さないように。
        // CloseAsync で _hub を先に null にするので、自分で切断したときの Closed もここで無視される）
        bool IsCurrent() => ReferenceEquals(hub, _hub);

        hub.Reconnecting += _ =>
        {
            if (!IsCurrent()) return Task.CompletedTask;
            Write("Connection lost. Reconnecting...", LogLevel.Warn);
            Post(() => SetState(ServerConnectionState.Reconnecting));
            return Task.CompletedTask;
        };

        // つなぎ直すと SignalR の ConnectionId が変わる。サーバーは前の SignalR が切れた時点で接続を解放しているので、
        // 接続を申し込み直す（ほかのアプリが先につないでいたら、切断した状態にする）
        hub.Reconnected += async newConnectionId =>
        {
            if (!IsCurrent()) return;
            try
            {
                await RequestSessionAsync();
                Write("Reconnected.");
                Post(() => SetState(ServerConnectionState.Connected));
            }
            catch (Exception e)
            {
                Write($"Reconnected, but could not connect again: {e.Message}", LogLevel.Error);
                Post(() => _ = DisconnectAsync());
            }
        };

        // つなぎ直しをあきらめた（サーバーが止まったままなど）
        hub.Closed += error =>
        {
            Post(() =>
            {
                if (!IsCurrent()) return;
                Write("Disconnected from the server.", LogLevel.Error);
                _sessionId = null;
                ServerName = null;
                _ = CloseAsync();
                SetState(ServerConnectionState.Disconnected);
            });
            return Task.CompletedTask;
        };

        return hub;
    }

    /// <summary>REST で接続を申し込む。断られたら、サーバーが返した理由を ServerConnectionException にする</summary>
    private async Task RequestSessionAsync()
    {
        var http = _http ?? throw new InvalidOperationException("Not connecting.");
        var request = new ConnectRequest(Protocol.Version, Environment.MachineName, _hub?.ConnectionId);
        using var response = await http.PostAsJsonAsync(ApiRoutes.Connect, request);

        if (!response.IsSuccessStatusCode)
        {
            // サーバーは断る理由を ProblemDetails の detail に入れて返す
            var detail = await ReadProblemDetailAsync(response);
            throw new ServerConnectionException(detail ?? $"The server refused the connection ({(int)response.StatusCode}).");
        }

        var result = await response.Content.ReadFromJsonAsync<ConnectResponse>()
                     ?? throw new ServerConnectionException("The server returned an empty response.");
        _sessionId = result.SessionId;
        ServerName = result.ServerName;
        Write($"Connected to {result.ServerName}.");
    }

    private static async Task<string?> ReadProblemDetailAsync(HttpResponseMessage response)
    {
        try
        {
            var problem = await response.Content.ReadFromJsonAsync<ProblemResponse>();
            return problem?.Detail;
        }
        catch (Exception e) when (e is System.Text.Json.JsonException or NotSupportedException)
        {
            return null;   // ProblemDetails の形でなかった（プロキシのエラーページなど）
        }
    }

    // ProblemDetails のうち、使うところだけ（ASP.NET Core のクラスを参照しないで済むように）
    private sealed record ProblemResponse(string? Title, string? Detail);

    private async Task CloseAsync()
    {
        _sessionId = null;
        ServerName = null;
        var hub = _hub;
        _hub = null;
        if (hub is not null) await hub.DisposeAsync();
        _http?.Dispose();
        _http = null;
    }

    private void SetState(ServerConnectionState state)
    {
        State = state;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Post(Action action)
    {
        if (_ui is null) action();
        else _ui.Post(_ => action(), null);
    }

    private void Write(string message, LogLevel? level = null) => _log.Write(message, level, LoggerName);

    private static LogLevel ToLogLevel(ProgressLevel level) => level switch
    {
        ProgressLevel.Warning => LogLevel.Warn,
        ProgressLevel.Error => LogLevel.Error,
        _ => LogLevel.Info,
    };
}
