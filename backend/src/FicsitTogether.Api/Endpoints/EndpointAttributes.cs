using System.Diagnostics.CodeAnalysis;

namespace FicsitTogether.Api.Endpoints;

[AttributeUsage(AttributeTargets.Class)]
public abstract class EndpointRouteAttribute(string method, string pattern) : Attribute
{
    public string Method => method;

    public string Pattern => pattern;
}

public sealed class GetAttribute([StringSyntax("Route")] string pattern) : EndpointRouteAttribute(HttpMethods.Get, pattern);

public sealed class PostAttribute([StringSyntax("Route")] string pattern) : EndpointRouteAttribute(HttpMethods.Post, pattern);

public sealed class PutAttribute([StringSyntax("Route")] string pattern) : EndpointRouteAttribute(HttpMethods.Put, pattern);

public sealed class DeleteAttribute([StringSyntax("Route")] string pattern) : EndpointRouteAttribute(HttpMethods.Delete, pattern);
