using FicsitTogether.Core.Abstractions;
using FicsitTogether.Core.Common;
using FicsitTogether.Database.Repositories;
using MediatR;
using Microsoft.Extensions.Logging;

namespace FicsitTogether.Core.Projects;

public sealed record DeleteProjectCommand(Guid ProjectId) : IRequest, IRequireProjectEdit;

internal sealed class DeleteProjectHandler(IProjectRepository projects, ICurrentUser currentUser, ILogger<DeleteProjectHandler> logger)
    : IRequestHandler<DeleteProjectCommand>
{
    public async Task Handle(DeleteProjectCommand request, CancellationToken cancellationToken)
    {
        await projects.DeleteAsync(request.ProjectId, cancellationToken);
        logger.ProjectDeleted(currentUser.User.Id, request.ProjectId);
    }
}
