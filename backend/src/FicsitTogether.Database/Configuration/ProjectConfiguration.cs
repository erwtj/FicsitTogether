using FicsitTogether.Database.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FicsitTogether.Database.Configuration;

internal sealed class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
    public void Configure(EntityTypeBuilder<Project> project)
    {
        project.ToTable("projects");
        project.HasKey(p => p.Id).HasName("projects_pk");

        project.Property(p => p.Id).HasColumnName("id").ValueGeneratedNever();
        project.Property(p => p.DirectoryId).HasColumnName("parent_directory");
        project.Property(p => p.Name).HasColumnName("name");
        project.Property(p => p.Description).HasColumnName("description");
        project.Property(p => p.Chart).HasColumnName("chart").HasColumnType("jsonb");
        project.Property(p => p.Public).HasColumnName("public").HasDefaultValue(false);
        project.Property(p => p.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");

        project.HasOne<ProjectDirectory>().WithMany().HasForeignKey(p => p.DirectoryId)
            .OnDelete(DeleteBehavior.Cascade).HasConstraintName("projects_directories_id_fk");

        project.HasIndex(p => p.DirectoryId).HasDatabaseName("idx_projects_parent_directory");
        // For sorting the contents of a directory
        project.HasIndex(p => new { p.DirectoryId, p.CreatedAt, p.Id }).HasDatabaseName("idx_projects_parent_created");
        project.HasIndex(p => p.Public).HasFilter("public = true").HasDatabaseName("idx_projects_public");
    }
}
