using DockSample.Contracts;
using DockSample.Server;
using Microsoft.Extensions.Logging.EventLog;

// --install-service / --uninstall-service なら、サービスの登録・削除だけして終わる（インストーラのカスタム動作から呼ぶ）
if (ServiceInstaller.TryRun(args) is { } exitCode) return exitCode;

var builder = WebApplication.CreateBuilder(args);

// Windows サービスとして起動されたときだけ、サービスとして動く（exe の隣の appsettings.json を読む・ログをイベントログに出す）。
// Visual Studio やコンソールで起動したときは何もしないので、デバッグは今までどおりできる
builder.Services.AddWindowsService(options => options.ServiceName = ServiceInstaller.ServiceName);
// イベントログの出し元の名前を、登録したもの（ServiceInstaller.EventSource）に合わせる。
// イベントログは Windows だけなので、外側と（ラムダの中は別に調べられるため）内側の両方で確かめる
if (OperatingSystem.IsWindows())
{
    builder.Services.Configure<EventLogSettings>(settings =>
    {
        if (OperatingSystem.IsWindows()) settings.SourceName = ServiceInstaller.EventSource;
    });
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

app.Run();
return 0;
