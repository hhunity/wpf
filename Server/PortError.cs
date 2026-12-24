using System.Net.Sockets;
using Microsoft.AspNetCore.Connections;

namespace DockSample.Server;

/// <summary>待ち受けに失敗した例外を、直し方の分かるメッセージにする</summary>
public static class PortError
{
    /// <summary>ポートが使えなかったことによる失敗ならメッセージ、それ以外の失敗なら null（そのまま例外にする）</summary>
    /// <param name="error">app.Run が投げた例外</param>
    /// <param name="configuredUrls">待ち受ける URL（設定の Urls。F5 のときは launchSettings.json の値）</param>
    public static string? Describe(Exception error, string? configuredUrls)
    {
        var urls = configuredUrls ?? "the configured URL";
        for (var e = (Exception?)error; e is not null; e = e.InnerException)
        {
            switch (e)
            {
                case AddressInUseException:
                case SocketException { SocketErrorCode: SocketError.AddressAlreadyInUse }:
                    return $"Could not listen on {urls}: the port is already in use by another program. " +
                           "Stop that program, or change \"Urls\" in appsettings.json (and the Server URL in the app) to another port.";
                case SocketException { SocketErrorCode: SocketError.AccessDenied }:
                    // Hyper-V・WSL・Docker などが、まとまった範囲のポートを予約していると、これになる
                    return $"Could not listen on {urls}: Windows does not allow this port (it may be reserved). " +
                           "Check with \"netsh interface ipv4 show excludedportrange protocol=tcp\", " +
                           "and change \"Urls\" in appsettings.json (and the Server URL in the app) to a port outside those ranges.";
            }
        }
        return null;
    }
}
