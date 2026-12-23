using FicsitTogether.Core.Abstractions;
using FicsitTogether.Core.Common;
using FicsitTogether.Database.Entities;
using FicsitTogether.Database.Repositories;
using FicsitTogether.DtoLib;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging;

namespace FicsitTogether.Core.Projects;

public sealed record CreateProjectCommand(Guid DirectoryId, string? Name, string? Description) : IRequest<ProjectDto>, IRequireDirectoryEdit;

internal sealed class CreateProjectValidator : AbstractValidator<CreateProjectCommand>
{
    public CreateProjectValidator()
    {
        RuleFor(command => command.DirectoryId).RequiredId();
        RuleFor(command => command.Name).RequiredText("Project name", Limits.MaxNameLength);
        RuleFor(command => command.Description).RequiredText("Project description", Limits.MaxDescriptionLength);
    }
}

internal sealed class CreateProjectHandler(
    IProjectRepository projects,
    ProjectLimits limits,
    ICurrentUser currentUser,
    ILogger<CreateProjectHandler> logger)
    : IRequestHandler<CreateProjectCommand, ProjectDto>
{
    public async Task<ProjectDto> Handle(CreateProjectCommand request, CancellationToken cancellationToken)
    {
        if (request.DirectoryId == currentUser.User.RootDirectoryId)
            throw new BadRequestException("Not allowed to make projects in root directory!");

        await limits.EnsureRoomForProjectAsync(request.DirectoryId, cancellationToken);

        var project = new Project
        {
            Id = Guid.NewGuid(),
            DirectoryId = request.DirectoryId,
            Name = request.Name!,
            Description = request.Description!,
            Chart = ChartDataDto.Empty.ToJson(),
        };
        await projects.CreateAsync(project, cancellationToken);
        logger.ProjectCreated(currentUser.User.Id, project.Id, project.DirectoryId);

        return new ProjectDto(project.Id, project.DirectoryId, project.Name, project.Description, project.Public);
    }
}
