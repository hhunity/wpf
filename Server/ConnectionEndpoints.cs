using DockSample.Contracts;
using Microsoft.AspNetCore.SignalR;

namespace DockSample.Server;

/// <summary>接続・切断の REST API</summary>
public static class ConnectionEndpoints
{
    public static void MapConnectionEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost(ApiRoutes.Connect, ConnectAsync)
            .WithName("Connect")
            .WithSummary("Connect to the server")
            .WithDescription("Only one client can be connected at a time. Progress is sent to the SignalR hub while connecting.")
            .Produces<ConnectResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict);

        app.MapPost(ApiRoutes.Disconnect, DisconnectAsync)
            .WithName("Disconnect")
            .WithSummary("Disconnect from the server")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> ConnectAsync(
        ConnectRequest request,
        SessionManager sessions,
        IHubContext<ProgressHub, IProgressClient> hub,
        IConfiguration config,
        ILogger<SessionManager> logger,
        CancellationToken cancel)
    {
        if (request.ProtocolVersion != Protocol.Version)
        {
            return Results.Problem(
                $"Protocol version mismatch. Client: {request.ProtocolVersion}, Server: {Protocol.Version}.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (sessions.TryBegin(request.ClientName, request.HubConnectionId) is not { } sessionId)
            return Results.Problem("Another client is already connected.", statusCode: StatusCodes.Status409Conflict);

        try
        {
            // 雛形なので、基盤につなぐ処理の代わりに、待ちながら進捗を流すだけ。
            // 実際には、ここで MQTT のブローカーにつなぐ・基盤を探す、などをして、その都度 Send で進捗を流す
            string[] steps = ["Opening MQTT broker connection", "Searching for boards", "Reading board settings", "Ready"];
            for (var i = 0; i < steps.Length; i++)
            {
                await Send(hub, ProgressLevel.Info, steps[i], (i + 1) * 100 / steps.Length);
                await Task.Delay(500, cancel);
            }
        }
        catch
        {
            // 途中で失敗した・アプリが待つのをやめた（cancel）ときは、使用中のまま残さない
            sessions.End(sessionId);
            await Send(hub, ProgressLevel.Error, "Connection failed.");
            throw;
        }

        logger.LogInformation("{Client} connected. Session {Session}", request.ClientName, sessionId);
        return Results.Ok(new ConnectResponse(sessionId, config["ServerName"] ?? "Server", Protocol.Version));
    }

    private static async Task<IResult> DisconnectAsync(
        DisconnectRequest request,
        SessionManager sessions,
        IHubContext<ProgressHub, IProgressClient> hub,
        ILogger<SessionManager> logger)
    {
        if (!sessions.End(request.SessionId))
            return Results.Problem("The session was not found. It may already be disconnected.", statusCode: StatusCodes.Status404NotFound);

        await Send(hub, ProgressLevel.Info, "Disconnected.");
        logger.LogInformation("Session {Session} disconnected.", request.SessionId);
        return Results.NoContent();
    }

    // つなぐアプリは1台だけなので、つながっている全部（All）に送る
    private static Task Send(IHubContext<ProgressHub, IProgressClient> hub, ProgressLevel level, string message, int? percent = null) =>
        hub.Clients.All.ReceiveProgress(new ProgressLog(DateTimeOffset.Now, level, message, percent));
}
