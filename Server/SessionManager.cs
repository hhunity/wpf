namespace DockSample.Server;

/// <summary>
/// 今つながっているアプリ（1台だけ）を覚えておく。
/// 接続の途中（進捗を流している間）も「使用中」にしておく。そうしないと、2台が同時に接続を始めたとき、両方が通ってしまうため
/// </summary>
public class SessionManager
{
    private readonly Lock _lock = new();
    private Session? _current;

    private sealed record Session(Guid Id, string ClientName, string? HubConnectionId);

    /// <summary>使用中にする。ほかのアプリが使用中なら null</summary>
    public Guid? TryBegin(string clientName, string? hubConnectionId)
    {
        lock (_lock)
        {
            if (_current is not null) return null;
            _current = new Session(Guid.NewGuid(), clientName, hubConnectionId);
            return _current.Id;
        }
    }

    /// <summary>その番号の接続を解放する。番号が違えば（もう切れている・ほかのアプリの番号）false</summary>
    public bool End(Guid sessionId)
    {
        lock (_lock)
        {
            if (_current?.Id != sessionId) return false;
            _current = null;
            return true;
        }
    }

    /// <summary>
    /// SignalR が切れたときに呼ぶ。その SignalR で申し込んだ接続なら解放する
    /// （アプリが切断の API を呼ばずに終わっても、使用中のまま残らないように）
    /// </summary>
    public string? EndByHubConnection(string hubConnectionId)
    {
        lock (_lock)
        {
            if (_current is null || _current.HubConnectionId != hubConnectionId) return null;
            var name = _current.ClientName;
            _current = null;
            return name;
        }
    }
}
