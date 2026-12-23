using FicsitTogether.Core.Abstractions;
using FicsitTogether.DtoLib;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FicsitTogether.Api.Endpoints.Users;

[Get("/api/users/me")]
public sealed class GetCurrentUser(ICurrentUser currentUser) : Endpoint<NoRequest, Ok<FullUserInfoDto>>
{
    public override Task<Ok<FullUserInfoDto>> HandleAsync(NoRequest request, CancellationToken cancellationToken)
    {
        var user = currentUser.User;
        return Task.FromResult(TypedResults.Ok(new FullUserInfoDto(user.Id, user.Username, user.RootDirectoryId, user.CreatedAt)));
    }
}
