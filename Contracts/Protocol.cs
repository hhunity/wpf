namespace DockSample.Contracts;

/// <summary>
/// 通信の決まりの版。アプリとサーバーで違うと、接続のときに断る（古いアプリが新しいサーバーにつながって、
/// データの形の違いで分かりにくい壊れ方をするのを防ぐため）。やりとりの形を、互換性のない形に変えたら 1 増やす
/// </summary>
public static class Protocol
{
    public const int Version = 1;
}

/// <summary>REST の URL と SignalR のハブの場所。両側で同じ文字列を使うため、ここにまとめる</summary>
public static class ApiRoutes
{
    public const string Connect = "/api/connect";
    public const string Disconnect = "/api/disconnect";
    public const string ProgressHub = "/hubs/progress";
}
