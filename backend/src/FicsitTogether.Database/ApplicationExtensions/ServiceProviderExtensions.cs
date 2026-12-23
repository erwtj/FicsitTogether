using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FicsitTogether.Database.ApplicationExtensions;

public static class ServiceProviderExtensions
{
    /// <summary>Creates or updates the tables.</summary>
    public static async Task UseFicsitTogetherDatabaseAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    }
}
