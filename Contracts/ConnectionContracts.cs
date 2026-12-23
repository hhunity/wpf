using System.ComponentModel;

namespace DockSample.Contracts;

/// <summary>接続の申し込み</summary>
/// <param name="ProtocolVersion">アプリの通信の決まりの版（<see cref="Protocol.Version"/>）</param>
/// <param name="ClientName">ログに出すための、アプリの名前</param>
/// <param name="HubConnectionId">
/// 先につないだ SignalR の ConnectionId。省略可。渡しておくと、アプリが切断の API を呼ばずに終わった
/// （落ちた・ネットワークが切れた）ときでも、SignalR が切れたのを合図にサーバーが接続を解放できる
/// </param>
public record ConnectRequest(
    // [DefaultValue]：OpenAPI の説明書に「既定値 = 今の版」と書かれ、Swagger UI の Try it out の例にもこの値が入る
    // （書かないと例が 0 になり、ブラウザで試すたびに書き換えが必要になるため）
    [property: DefaultValue(Protocol.Version)] int ProtocolVersion,
    [property: DefaultValue("Swagger UI")] string ClientName,
    string? HubConnectionId = null);

/// <summary>接続の結果</summary>
/// <param name="SessionId">切断のときに渡す番号</param>
/// <param name="ServerName">サーバーの名前（appsettings.json の ServerName）</param>
/// <param name="ProtocolVersion">サーバーの通信の決まりの版</param>
public record ConnectResponse(Guid SessionId, string ServerName, int ProtocolVersion);

/// <summary>切断の申し込み</summary>
public record DisconnectRequest(Guid SessionId);
