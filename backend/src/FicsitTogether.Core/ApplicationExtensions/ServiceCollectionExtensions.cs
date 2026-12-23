using FicsitTogether.Core.Charts;
using FicsitTogether.Core.Collaboration;
using FicsitTogether.Core.Common;
using FicsitTogether.Core.Projects;
using FicsitTogether.Database.ApplicationExtensions;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FicsitTogether.Core.ApplicationExtensions;

public static class ServiceCollectionExtensions
{
    /// <summary>Adds the handlers with their validators, and the services they use.</summary>
    public static IServiceCollection AddFicsitTogetherCore(this IServiceCollection services, IConfiguration configuration)
    {
        var assembly = typeof(ServiceCollectionExtensions).Assembly;

        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);
        services.AddMediatR(options => options
            .RegisterServicesFromAssembly(assembly)
            // In this order: a request has to be valid before we look up what it is about
            .AddOpenBehavior(typeof(ValidationBehavior<,>))
            .AddOpenBehavior(typeof(AuthorizationBehavior<,>)));

        services.AddScoped<AccessService>();
        services.AddScoped<ProjectLimits>();
        services.AddSingleton<ChartSanitizer>();
        services.AddSingleton<ProjectSessionManager>();
        services.TryAddSingleton(TimeProvider.System);

        return services.AddDependencies(configuration);
    }

    private static IServiceCollection AddDependencies(this IServiceCollection services, IConfiguration configuration) =>
        services.AddFicsitTogetherDatabase(configuration);
}
