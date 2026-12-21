using FicsitTogether.Core.Abstractions;
using FicsitTogether.Core.Common;
using MediatR;

namespace FicsitTogether.Core.Projects;

public sealed record DeleteProjectCommand(Guid ProjectId) : IRequest, IRequireProjectEdit;

internal sealed class DeleteProjectHandler(IProjectRepository projects) : IRequestHandler<DeleteProjectCommand>
{
    public Task Handle(DeleteProjectCommand request, CancellationToken cancellationToken) =>
        projects.DeleteAsync(request.ProjectId, cancellationToken);
}
