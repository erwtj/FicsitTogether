using Microsoft.Extensions.Logging;

namespace FicsitTogether.Core.Collaboration;

internal static partial class ProjectSessionLogger
{
    [LoggerMessage(LogLevel.Information, "User {UserId} opened project {ProjectId}, which is now open in {Editors} editors")]
    public static partial void EditorJoined(this ILogger<ProjectSession> logger, Guid userId, Guid projectId, int editors);

    [LoggerMessage(LogLevel.Information, "User {UserId} closed project {ProjectId}, which is still open in {Editors} editors")]
    public static partial void EditorLeft(this ILogger<ProjectSession> logger, Guid userId, Guid projectId, int editors);

    /// <summary>Not for every day: this happens every few seconds while someone is editing.</summary>
    [LoggerMessage(LogLevel.Debug, "Saved project {ProjectId} with {Nodes} nodes and {Edges} edges")]
    public static partial void ProjectSaved(this ILogger<ProjectSession> logger, Guid projectId, int nodes, int edges);

    [LoggerMessage(LogLevel.Warning, "Project {ProjectId}: {Nodes} nodes and {Edges} edges are invalid and were not saved")]
    public static partial void InvalidContentSkipped(this ILogger<ProjectSession> logger, Guid projectId, int nodes, int edges);

    [LoggerMessage(LogLevel.Error, "Could not save project {ProjectId}, will try again. Failed attempts: {FailedSaves}")]
    public static partial void SaveFailed(this ILogger<ProjectSession> logger, Exception exception, Guid projectId, int failedSaves);
}
