using FicsitTogether.Core.Charts;
using FicsitTogether.Core.Collaboration;
using FicsitTogether.Core.Common;
using FicsitTogether.Core.Projects;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FicsitTogether.Core;

public static class DependencyInjection
{
    public static IServiceCollection AddCore(this IServiceCollection services)
    {
        var assembly = typeof(DependencyInjection).Assembly;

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
        return services;
    }
}
