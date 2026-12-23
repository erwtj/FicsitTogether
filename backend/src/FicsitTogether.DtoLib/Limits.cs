namespace FicsitTogether.DtoLib;

/// <summary>The frontend has the same limits in <c>dtolib/src/constraints.ts</c>. A unit test checks that they are equal.</summary>
public static class Limits
{
    public const int MaxNameLength = 35;
    public const int MaxDescriptionLength = 255;

    /// <summary>How many levels deep a directory can be nested.</summary>
    public const int MaxDirectoryDepth = 8;
    public const int MaxDirectoriesPerDirectory = 10;
    public const int MaxProjectsPerDirectory = 20;
    public const int MaxDirectoriesPerUser = 50;
    public const int MaxProjectsPerUser = 200;

    /// <summary>Only checked for uploads. Everywhere else the maximum number of nodes and edges limits the size.</summary>
    public const int MaxProjectSizeBytes = 10 * 1024 * 1024;

    public const int MaxChartNodes = 2000;
    public const int MaxChartEdges = 5000;

    /// <summary>Movable (waypoint) points per edge.</summary>
    public const int MaxMovablePoints = 20;
}
