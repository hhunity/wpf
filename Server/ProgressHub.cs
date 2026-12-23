using DockSample.Contracts;
using Microsoft.AspNetCore.SignalR;

namespace DockSample.Server;

/// <summary>
/// 進捗のログをアプリに流す SignalR のハブ。アプリからは呼ばれず、送るのはサーバーの処理（IHubContext）から。
/// ここで受け持つのは、SignalR が切れたときの後始末だけ
/// </summary>
public class ProgressHub(SessionManager sessions, ILogger<ProgressHub> logger) : Hub<IProgressClient>
{
    public override Task OnDisconnectedAsync(Exception? exception)
    {
        if (sessions.EndByHubConnection(Context.ConnectionId) is { } client)
            logger.LogWarning("SignalR connection of {Client} was lost. Released the session.", client);
        return base.OnDisconnectedAsync(exception);
    }
}
