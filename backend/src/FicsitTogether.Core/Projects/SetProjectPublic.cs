using FicsitTogether.Core.Abstractions;
using FicsitTogether.Core.Common;
using FluentValidation;
using MediatR;

namespace FicsitTogether.Core.Projects;

public sealed record SetProjectPublicCommand(Guid ProjectId, bool? IsPublic) : IRequest, IRequireProjectEdit;

internal sealed class SetProjectPublicValidator : AbstractValidator<SetProjectPublicCommand>
{
    public SetProjectPublicValidator() =>
        RuleFor(command => command.IsPublic).NotNull().WithMessage("isPublic field is required");
}

internal sealed class SetProjectPublicHandler(IProjectRepository projects) : IRequestHandler<SetProjectPublicCommand>
{
    public Task Handle(SetProjectPublicCommand request, CancellationToken cancellationToken) =>
        projects.SetPublicAsync(request.ProjectId, request.IsPublic!.Value, cancellationToken);
}
