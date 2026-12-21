using FicsitTogether.Core.Abstractions;
using FicsitTogether.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FicsitTogether.Database.Repositories;

internal sealed class UserRepository(AppDbContext db) : IUserRepository
{
    public Task<User?> GetByAuth0IdAsync(string auth0Id, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking().SingleOrDefaultAsync(user => user.Auth0Id == auth0Id, cancellationToken);

    public Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking().SingleOrDefaultAsync(user => user.Username == username, cancellationToken);

    public async Task<bool> TryCreateAsync(User user, ProjectDirectory rootDirectory, CancellationToken cancellationToken)
    {
        db.Users.Add(user);
        db.Directories.Add(rootDirectory);

        try
        {
            await db.SaveChangesAsync(cancellationToken); // One transaction, so there is never a user without a root directory
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return false;
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        db.Users.Where(user => user.Id == id).ExecuteDeleteAsync(cancellationToken);
}
