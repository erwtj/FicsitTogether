using System.Reflection;

namespace FicsitTogether.Api.Endpoints;

public static class EndpointDiscovery
{
    private static readonly MethodInfo MapMethod =
        typeof(EndpointDiscovery).GetMethod(nameof(Map), BindingFlags.NonPublic | BindingFlags.Static)!;

    /// <summary>Maps every class in the assembly that extends <see cref="Endpoint{TRequest,TResult}"/>.</summary>
    public static IEndpointRouteBuilder MapEndpoints(this IEndpointRouteBuilder routes, Assembly assembly)
    {
        foreach (var type in assembly.GetTypes().Where(type => !type.IsAbstract))
        {
            if (FindEndpointBase(type) is not { } endpointBase) continue;

            var route = type.GetCustomAttribute<EndpointRouteAttribute>()
                ?? throw new InvalidOperationException($"{type.Name} is an endpoint without a route. Add [Get], [Post], [Put] or [Delete].");

            MapMethod.MakeGenericMethod([type, .. endpointBase.GetGenericArguments()]).Invoke(null, [routes, route]);
        }

        return routes;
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
        where TResult : IResult
    {
        var create = ActivatorUtilities.CreateFactory<TEndpoint>([]);

        routes
            .MapMethods(route.Pattern, [route.Method], ([AsParameters] TRequest request, HttpContext context) =>
                create(context.RequestServices, []).HandleAsync(request, context.RequestAborted))
            .WithName(typeof(TEndpoint).Name)
            .WithMetadata([.. typeof(TEndpoint).GetCustomAttributes(inherit: true)]);
    }
}
