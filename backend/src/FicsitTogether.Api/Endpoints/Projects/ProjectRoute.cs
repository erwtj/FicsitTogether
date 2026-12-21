namespace FicsitTogether.Api.Endpoints.Projects;

/// <summary>For endpoints that only need the id in the route.</summary>
public sealed record ProjectRoute(Guid ProjectId);
