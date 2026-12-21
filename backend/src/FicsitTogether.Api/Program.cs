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

await app.Services.MigrateDatabaseAsync();
await app.RunAsync();
