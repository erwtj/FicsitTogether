using FicsitTogether.Api.Collaboration;
using FicsitTogether.Core.Common;
using Microsoft.AspNetCore.Authorization;

namespace FicsitTogether.Api.Auth;

/// <summary>The user has to be able to edit the project they want to connect to.</summary>
internal sealed class ProjectAccessRequirement : IAuthorizationRequirement
{
    public const string Policy = "ProjectAccess";
}

internal sealed class ProjectAccessHandler(AccessService access) : AuthorizationHandler<ProjectAccessRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, ProjectAccessRequirement requirement)
    {
        // Only checked when connecting. A connection keeps the access it had at that moment
        if (context.Resource is HttpContext http
            && http.GetUser() is { } user
            && ProjectHub.GetProjectId(http) is { } projectId
            && await access.CanEditProjectAsync(user, projectId, http.RequestAborted))
        {
            context.Succeed(requirement);
        }
    }
}
