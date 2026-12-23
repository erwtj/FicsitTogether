using FicsitTogether.Core.Users;
using MediatR;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FicsitTogether.Api.Endpoints.Users;

[Delete("/api/users/me")]
public sealed class DeleteCurrentUser(ISender sender) : Endpoint<NoRequest, NoContent>
{
    public override async Task<NoContent> HandleAsync(NoRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteCurrentUserCommand(), cancellationToken);
        return TypedResults.NoContent();
    }
}
