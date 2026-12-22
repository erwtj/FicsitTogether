using FicsitTogether.Api.Auth;
using FicsitTogether.Api.Collaboration;
using FicsitTogether.Api.Endpoints;
using FicsitTogether.Api.Infrastructure;
using FicsitTogether.Core;
using FicsitTogether.Database;

var builder = WebApplication.CreateBuilder(args);
builder.AddEnvFile();

var settings = AppSettings.Read(builder.Configuration);
builder.WebHost.ConfigureKestrel(options => options.Listen(settings));

if (!string.IsNullOrEmpty(settings.SeqUrl)) builder.Logging.AddSeq(settings.SeqUrl, settings.SeqApiKey);

builder.Services.AddSingleton(settings);
builder.Services.AddCore();
builder.Services.AddDatabase(settings.DatabaseUrl);
builder.Services.AddAuth0(settings);
builder.Services.AddCollaboration();
builder.Services.AddPublicRateLimit(settings);
builder.Services.AddExceptionHandler<ExceptionHandler>();
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true); // So ExceptionHandler can add a body
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(settings.CorsOrigin)
    .WithMethods("GET", "POST", "PUT", "DELETE", "OPTIONS")
    .WithHeaders("Content-Type", "Authorization")
    .AllowCredentials()));

var app = builder.Build();

if (TrustedProxies.Parse(settings.TrustProxy) is { } forwardedHeaders) app.UseForwardedHeaders(forwardedHeaders);
if (app.Environment.IsDevelopment()) app.UseMiddleware<TimingMiddleware>();
app.UseCors();
app.UseExceptionHandler(_ => { });
app.UseRateLimiter();
app.UseAuthentication();
app.UseMiddleware<CurrentUserMiddleware>();
app.UseAuthorization();

app.MapEndpoints(typeof(Program).Assembly);
app.MapCollaboration();

try
{
    await app.Services.MigrateDatabaseAsync();
    await app.StartAsync();
    await app.WaitForShutdownAsync();
}
finally
{
    // Sends the last logs to Seq, which blocks for minutes when it can't be reached. All projects are already saved here
    var disposing = Task.Run(async () => await app.DisposeAsync());
    await await Task.WhenAny(disposing, Task.Delay(TimeSpan.FromSeconds(3)));
}
