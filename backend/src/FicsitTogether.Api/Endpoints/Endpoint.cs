namespace FicsitTogether.Api.Endpoints;

/// <summary>
/// One route of the API. Extend this and add an attribute like <see cref="GetAttribute"/>, and the endpoint is found and
/// mapped at startup. A new instance is made for every request, so the constructor can ask for any service.
/// <para>
/// Everyone needs to be logged in, unless the class has <c>[AllowAnonymous]</c>. Other attributes that ASP.NET Core allows
/// on endpoints work as well.
/// </para>
/// </summary>
/// <typeparam name="TRequest">
/// A record of which every property is bound separately, from the route or with <c>[FromBody]</c>. Use
/// <see cref="NoRequest"/> when there is nothing to bind.
/// </typeparam>
/// <typeparam name="TResult">What the endpoint returns, for example <c>Ok&lt;ProjectDto&gt;</c>. For errors, throw an <c>AppException</c>.</typeparam>
public abstract class Endpoint<TRequest, TResult>
    where TRequest : notnull
    where TResult : IResult
{
    public abstract Task<TResult> HandleAsync(TRequest request, CancellationToken cancellationToken);
}

public sealed record NoRequest;
