using FicsitTogether.Database.Entities;

namespace FicsitTogether.Core.Abstractions;

/// <summary>The user who sent the request. Not available in public requests.</summary>
public interface ICurrentUser
{
    User User { get; }
}
