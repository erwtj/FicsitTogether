namespace FicsitTogether.Core.Abstractions;

public interface IIdentityProvider
{
    Task DeleteUserAsync(string auth0Id, CancellationToken cancellationToken);
}
