using FicsitTogether.Api.ApplicationExtensions;

var builder = WebApplication.CreateBuilder(args);
builder.AddEnvFile();
builder.Services.AddFicsitTogetherApi(builder.Configuration);

var app = builder.Build();
try
{
    await app.UseFicsitTogetherApiAsync();
    await app.StartAsync();
    await app.WaitForShutdownAsync();
}
finally
{
    // Sends the last logs to Seq, which blocks for minutes when it can't be reached. All projects are already saved here
    var disposing = Task.Run(async () => await app.DisposeAsync());
    await await Task.WhenAny(disposing, Task.Delay(TimeSpan.FromSeconds(3)));
}
