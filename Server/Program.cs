using DockSample.Contracts;
using DockSample.Server;

var builder = WebApplication.CreateBuilder(args);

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
