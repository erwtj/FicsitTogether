using FicsitTogether.Core.Abstractions;
using FicsitTogether.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace FicsitTogether.Database.Repositories;

internal sealed class UserRepository(AppDbContext db) : IUserRepository
{
    public Task<User?> GetByAuth0IdAsync(string auth0Id, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking().SingleOrDefaultAsync(user => user.Auth0Id == auth0Id, cancellationToken);

    public Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking().SingleOrDefaultAsync(user => user.Username == username, cancellationToken);

    public async Task<bool> TryCreateAsync(User user, ProjectDirectory rootDirectory, CancellationToken cancellationToken)
    {
        // Several first requests at the same time are normal, and Entity Framework would log an error for all but one of them.
        // It is one statement, so there is never a user without a root directory
        var created = await db.Database.ExecuteSqlAsync($"""
            WITH new_user AS (
                INSERT INTO users (id, username, auth0_id, root_directory)
                VALUES ({user.Id.ToString()}, {user.Username}, {user.Auth0Id}, {user.RootDirectoryId.ToString()})
                ON CONFLICT DO NOTHING
                RETURNING id, root_directory
            )
            INSERT INTO directories (id, parent_directory, owner, name)
            SELECT root_directory, root_directory, id, {rootDirectory.Name} FROM new_user
            """, cancellationToken);
        return created > 0;
    }

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        db.Users.Where(user => user.Id == id).ExecuteDeleteAsync(cancellationToken);
}
