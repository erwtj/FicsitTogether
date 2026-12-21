using FicsitTogether.Core.Abstractions;
using FicsitTogether.Database.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FicsitTogether.Database;

public static class DependencyInjection
{
    /// <param name="databaseUrl">A URL or a connection string, see <see cref="ConnectionString.FromUrl"/>.</param>
    public static IServiceCollection AddDatabase(this IServiceCollection services, string databaseUrl)
    {
        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(ConnectionString.FromUrl(databaseUrl)));
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IDirectoryRepository, DirectoryRepository>();
        services.AddScoped<IProjectRepository, ProjectRepository>();
        return services;
    }

    /// <summary>Creates or updates the tables.</summary>
    public static async Task MigrateDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync(cancellationToken);
    }
}
