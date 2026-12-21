using FicsitTogether.Core.Abstractions;
using FicsitTogether.Core.Users;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FicsitTogether.Api.Endpoints.Users;

[Get("/api/users/me")]
public sealed class GetCurrentUser(ICurrentUser currentUser) : Endpoint<NoRequest, Ok<FullUserDto>>
{
    public override Task<Ok<FullUserDto>> HandleAsync(NoRequest request, CancellationToken cancellationToken)
    {
        var user = currentUser.User;
        return Task.FromResult(TypedResults.Ok(new FullUserDto(user.Id, user.Username, user.RootDirectoryId, user.CreatedAt)));
    }
}
