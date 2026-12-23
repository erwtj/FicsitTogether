using DotNetEnv;

namespace FicsitTogether.Api.ApplicationExtensions;

public static class WebApplicationBuilderExtensions
{
    private const string EnvFileName = ".env";

    /// <summary>
    /// Adds the variables of a <c>.env</c> file to the configuration. It has to be in the working directory. During
    /// development it can also be in a directory above the binaries, so it works no matter how you start the backend.
    /// Real environment variables go first.
    /// </summary>
    public static void AddEnvFile(this WebApplicationBuilder builder)
    {
        var path = Path.GetFullPath(EnvFileName);
        if (!File.Exists(path) && builder.Environment.IsDevelopment()) path = FindAbove(AppContext.BaseDirectory);
        if (!File.Exists(path)) return;

        Env.NoClobber().Load(path);
        builder.Configuration.AddEnvironmentVariables();
    }

    private static string? FindAbove(string start)
    {
        for (var directory = new DirectoryInfo(start); directory is not null; directory = directory.Parent)
        {
            var path = Path.Combine(directory.FullName, EnvFileName);
            if (File.Exists(path)) return path;
        }

        return null;
    }
}
