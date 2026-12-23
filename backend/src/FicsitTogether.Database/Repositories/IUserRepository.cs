using FicsitTogether.Database.Entities;

namespace FicsitTogether.Database.Repositories;

public interface IUserRepository
{
    Task<User?> GetByAuth0IdAsync(string auth0Id, CancellationToken cancellationToken);
    Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken);

    /// <summary>Returns false when the user already exists, for example because of another request at the same time.</summary>
    Task<bool> TryCreateAsync(User user, ProjectDirectory rootDirectory, CancellationToken cancellationToken);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
