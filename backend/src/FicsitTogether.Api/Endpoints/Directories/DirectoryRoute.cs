namespace FicsitTogether.Api.Endpoints.Directories;

/// <summary>For endpoints that only need the id in the route.</summary>
public sealed record DirectoryRoute(Guid DirectoryId);
