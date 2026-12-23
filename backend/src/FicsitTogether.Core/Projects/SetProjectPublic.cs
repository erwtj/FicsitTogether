using FicsitTogether.Core.Abstractions;
using FicsitTogether.Core.Common;
using FicsitTogether.Database.Repositories;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging;

namespace FicsitTogether.Core.Projects;

public sealed record SetProjectPublicCommand(Guid ProjectId, bool? IsPublic) : IRequest, IRequireProjectEdit;

internal sealed class SetProjectPublicValidator : AbstractValidator<SetProjectPublicCommand>
{
    public SetProjectPublicValidator() =>
        RuleFor(command => command.IsPublic).NotNull().WithMessage("isPublic field is required");
}

internal sealed class SetProjectPublicHandler(IProjectRepository projects, ICurrentUser currentUser, ILogger<SetProjectPublicHandler> logger)
    : IRequestHandler<SetProjectPublicCommand>
{
    public async Task Handle(SetProjectPublicCommand request, CancellationToken cancellationToken)
    {
        await projects.SetPublicAsync(request.ProjectId, request.IsPublic!.Value, cancellationToken);
        logger.ProjectVisibilityChanged(currentUser.User.Id, request.ProjectId, request.IsPublic.Value);
    }
}
