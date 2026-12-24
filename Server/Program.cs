using DockSample.Contracts;
using DockSample.Server;
using Microsoft.Extensions.Hosting.WindowsServices;
using Microsoft.Extensions.Logging.EventLog;

// --install-service / --uninstall-service なら、サービスの登録・削除だけして終わる（インストーラのカスタム動作から呼ぶ）
if (ServiceInstaller.TryRun(args) is { } exitCode) return exitCode;

var builder = WebApplication.CreateBuilder(args);

// Windows サービスとして起動されたときだけ、サービスとして動く（exe の隣の appsettings.json を読む・ログをイベントログに出す）。
// Visual Studio やコンソールで起動したときは何もしないので、デバッグは今までどおりできる
builder.Services.AddWindowsService(options => options.ServiceName = ServiceInstaller.ServiceName);
// イベントログに出すのは、サービスとして動いているときだけにする。
// ASP.NET Core は Windows では、コンソールで動かしてもイベントログに書こうとする。イベントログの出し元は、
// --install-service（管理者）で登録しないとないので、登録していない PC で F5 や exe を直接動かすと、
// 「出し元が登録されていない」エラーになるため（コンソールで動かすときは、画面のログで足りる）。
// Windows だけの型なので、OperatingSystem.IsWindows() で囲む（ラムダの中は別に調べられるので、中でも確かめる）
if (OperatingSystem.IsWindows())
{
    if (WindowsServiceHelpers.IsWindowsService())
    {
        // 出し元の名前を、--install-service で登録したもの（ServiceInstaller.EventSource）に合わせる
        builder.Services.Configure<EventLogSettings>(settings =>
        {
            if (OperatingSystem.IsWindows()) settings.SourceName = ServiceInstaller.EventSource;
        });
    }
    else
    {
        builder.Logging.AddFilter<EventLogLoggerProvider>(_ => false);
    }
}

builder.Services.AddOpenApi();       // /openapi/v1.json に API の説明書を出す
builder.Services.AddSignalR();
builder.Services.AddSingleton<SessionManager>();

var app = builder.Build();

app.MapOpenApi();
// Swagger UI（/swagger）。説明書は Swashbuckle ではなく、上の AddOpenApi（Microsoft の仕組み）で作ったものを読ませる
app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "DockSample Server v1"));
app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();

app.MapConnectionEndpoints();
app.MapHub<ProgressHub>(ApiRoutes.ProgressHub);

try
{
    app.Run();
    return 0;
}
catch (IOException e) when (PortError.Describe(e, builder.Configuration["Urls"]) is { } message)
{
    // 待ち受けられない（ポートをほかのプログラムが使っている・Windows が予約している）。
    // （ここで app.Urls は読まない。起動に失敗したあとは、読むと例外になり、この catch 自体が効かなくなるため）
    // 別のポートで勝手に動き出すとクライアントがつなげないので、分かるメッセージを残して、失敗（0 以外）で終わる。
    // サービスなら、このログはイベントログに出て、登録した設定どおり 5 秒後に再起動される（3 回まで）
    app.Logger.LogCritical("{Message}", message);
    return 1;
}
