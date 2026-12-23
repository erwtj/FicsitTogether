using FicsitTogether.Database.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FicsitTogether.Database.ApplicationExtensions;

public static class ServiceCollectionExtensions
{
    private const string DefaultUrl = "postgresql://postgres:postgres@localhost:5432/ficsittogether";

    /// <summary>
    /// Adds Entity Framework and the repositories. <c>DATABASE_URL</c> is a URL or a connection string, see
    /// <see cref="ConnectionString.FromUrl"/>.
    /// </summary>
    public static IServiceCollection AddFicsitTogetherDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        var url = configuration["DATABASE_URL"] is { Length: > 0 } value ? value : DefaultUrl;
        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(ConnectionString.FromUrl(url)));

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IDirectoryRepository, DirectoryRepository>();
        services.AddScoped<IProjectRepository, ProjectRepository>();
        return services;
    }
}
