using FicsitTogether.Database.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FicsitTogether.Database.Configuration;

internal sealed class ProjectDirectoryConfiguration : IEntityTypeConfiguration<ProjectDirectory>
{
    public void Configure(EntityTypeBuilder<ProjectDirectory> directory)
    {
        directory.ToTable("directories");
        directory.HasKey(d => d.Id).HasName("directories_pk");

        directory.Property(d => d.Id).HasColumnName("id").ValueGeneratedNever();
        directory.Property(d => d.ParentDirectoryId).HasColumnName("parent_directory");
        directory.Property(d => d.OwnerId).HasColumnName("owner");
        directory.Property(d => d.Name).HasColumnName("name");
        directory.Property(d => d.Public).HasColumnName("public").HasDefaultValue(false);
        directory.Property(d => d.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        directory.Ignore(d => d.IsRoot);

        directory.HasOne<ProjectDirectory>().WithMany().HasForeignKey(d => d.ParentDirectoryId)
            .OnDelete(DeleteBehavior.Cascade).HasConstraintName("directories_directories_id_fk");
        directory.HasOne<User>().WithMany().HasForeignKey(d => d.OwnerId)
            .OnDelete(DeleteBehavior.Cascade).HasConstraintName("directories_users_id_fk");

        directory.HasIndex(d => d.ParentDirectoryId).HasDatabaseName("idx_directories_parent_directory");
        directory.HasIndex(d => d.OwnerId).HasDatabaseName("idx_directories_owner");
        // For sorting the contents of a directory
        directory.HasIndex(d => new { d.ParentDirectoryId, d.CreatedAt, d.Id }).HasDatabaseName("idx_directories_parent_created");
        directory.HasIndex(d => d.Public).HasFilter("public = true").HasDatabaseName("idx_directories_public");
    }
}
