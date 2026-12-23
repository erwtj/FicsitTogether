using FicsitTogether.Database.ApplicationExtensions;

namespace FicsitTogether.Core.ApplicationExtensions;

public static class ServiceProviderExtensions
{
    /// <summary>What has to happen before the first request. Core itself has nothing to prepare, only what it depends on.</summary>
    public static Task UseFicsitTogetherCoreAsync(this IServiceProvider services) => services.UseDependenciesAsync();

    private static Task UseDependenciesAsync(this IServiceProvider services) => services.UseFicsitTogetherDatabaseAsync();
}
