using System.Reflection;

namespace FicsitTogether.Api.Endpoints;

/// <summary>Finds every class in this project that extends <see cref="Endpoint{TRequest,TResult}"/>.</summary>
internal static class EndpointDiscovery
{
    private static readonly MethodInfo MapMethod =
        typeof(EndpointDiscovery).GetMethod(nameof(Map), BindingFlags.NonPublic | BindingFlags.Static)!;

    public static IServiceCollection AddEndpoints(this IServiceCollection services)
    {
        foreach (var (type, _) in FindEndpoints()) services.AddScoped(type);
        return services;
    }

    public static IEndpointRouteBuilder MapEndpoints(this IEndpointRouteBuilder routes)
    {
        foreach (var (type, endpointBase) in FindEndpoints())
        {
            var route = type.GetCustomAttribute<EndpointRouteAttribute>()
                ?? throw new InvalidOperationException($"{type.Name} is an endpoint without a route. Add [Get], [Post], [Put] or [Delete].");

            MapMethod.MakeGenericMethod([type, .. endpointBase.GetGenericArguments()]).Invoke(null, [routes, route]);
        }

        return routes;
    }

    private static IEnumerable<(Type Type, Type EndpointBase)> FindEndpoints()
    {
        foreach (var type in typeof(EndpointDiscovery).Assembly.GetTypes().Where(type => !type.IsAbstract))
        {
            if (FindEndpointBase(type) is { } endpointBase) yield return (type, endpointBase);
        }
    }

    private static Type? FindEndpointBase(Type type)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.IsGenericType && current.GetGenericTypeDefinition() == typeof(Endpoint<,>)) return current;
        }

        return null;
    }

    private static void Map<TEndpoint, TRequest, TResult>(IEndpointRouteBuilder routes, EndpointRouteAttribute route)
        where TEndpoint : Endpoint<TRequest, TResult>
        where TRequest : notnull
        where TResult : IResult =>
        routes
            .MapMethods(route.Pattern, [route.Method], ([AsParameters] TRequest request, HttpContext context) =>
                context.RequestServices.GetRequiredService<TEndpoint>().HandleAsync(request, context.RequestAborted))
            .WithName(typeof(TEndpoint).Name)
            .WithMetadata([.. typeof(TEndpoint).GetCustomAttributes(inherit: true)]);
}
