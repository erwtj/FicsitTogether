using FicsitTogether.Core.Abstractions;
using FicsitTogether.Database.Repositories;
using MediatR;

namespace FicsitTogether.Core.Common;

// A request says what it does with a directory or project, and AuthorizationBehavior checks that the user may do that
// before the handler runs

public interface IDirectoryRequest
{
    Guid DirectoryId { get; }
}

public interface IProjectRequest
{
    Guid ProjectId { get; }
}

/// <summary>For the owner and everyone the directory, or one above it, is shared with.</summary>
public interface IRequireDirectoryEdit : IDirectoryRequest;

public interface IRequireDirectoryOwner : IDirectoryRequest;

/// <summary>For everyone, also without an account, when the directory or one above it is public.</summary>
public interface IRequirePublicDirectory : IDirectoryRequest;

public interface IRequireProjectEdit : IProjectRequest;

/// <summary>For everyone, also without an account, when the project or a directory above it is public.</summary>
public interface IRequirePublicProject : IProjectRequest;

public sealed class AuthorizationBehavior<TRequest, TResponse>(
    AccessService access,
    IDirectoryRepository directories,
    ICurrentUser currentUser)
    : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        switch (request)
        {
            case IRequireDirectoryEdit { DirectoryId: var id }:
                if (!await access.CanEditDirectoryAsync(currentUser.User, id, cancellationToken))
                    throw new ForbiddenException("Forbidden: You do not have access to this directory");
                break;

            case IRequireDirectoryOwner { DirectoryId: var id }:
                var directory = await directories.GetAsync(id, cancellationToken)
                    ?? throw new NotFoundException("Not Found: Directory does not exist");
                if (directory.OwnerId != currentUser.User.Id)
                    throw new ForbiddenException("Forbidden: You do not own this directory");
                break;

            case IRequirePublicDirectory { DirectoryId: var id }:
                if (!await access.IsPublicDirectoryAsync(id, cancellationToken))
                    throw new ForbiddenException("Forbidden: This directory is not publicly accessible");
                break;

            case IRequireProjectEdit { ProjectId: var id }:
                if (!await access.CanEditProjectAsync(currentUser.User, id, cancellationToken))
                    throw new ForbiddenException("Forbidden: You do not have access to this project");
                break;

            case IRequirePublicProject { ProjectId: var id }:
                if (!await access.IsPublicProjectAsync(id, cancellationToken))
                    throw new ForbiddenException("Forbidden: This project is not publicly accessible");
                break;
        }

        return await next(cancellationToken);
    }
}
