using FicsitTogether.Database.Entities;
using Microsoft.EntityFrameworkCore;

namespace FicsitTogether.Database;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<ProjectDirectory> Directories => Set<ProjectDirectory>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<DirectoryShare> DirectoryShares => Set<DirectoryShare>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        // Ids are stored as text, that is how the first version of the backend made the tables
        builder.Properties<Guid>().HaveConversion<string>().HaveColumnType("text");
    }

    protected override void OnModelCreating(ModelBuilder builder) =>
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
}
