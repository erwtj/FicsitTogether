using FicsitTogether.Database.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace FicsitTogether.Database.ApplicationExtensions;

public static class ServiceCollectionExtensions
{
    /// <summary>Adds Entity Framework and the repositories.</summary>
    public static IServiceCollection AddFicsitTogetherDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        var connection = new NpgsqlConnectionStringBuilder(configuration.GetRequiredSection("ConnectionStrings:Database").Value)
        {
            GssEncryptionMode = GssEncryptionMode.Disable, // Tries Kerberos first, which is not in the Docker image
        };
        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connection.ConnectionString));

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IDirectoryRepository, DirectoryRepository>();
        services.AddScoped<IProjectRepository, ProjectRepository>();
        return services;
    }
}
