using FicsitTogether.Database.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FicsitTogether.Database.Configuration;

internal sealed class DirectoryShareConfiguration : IEntityTypeConfiguration<DirectoryShare>
{
    public void Configure(EntityTypeBuilder<DirectoryShare> share)
    {
        share.ToTable("share_directories");
        share.HasKey(s => new { s.UserId, s.DirectoryId }).HasName("share_directories_pk");

        share.Property(s => s.UserId).HasColumnName("user");
        share.Property(s => s.DirectoryId).HasColumnName("directory");

        share.HasOne<User>().WithMany().HasForeignKey(s => s.UserId)
            .OnDelete(DeleteBehavior.Cascade).HasConstraintName("share_directories_users_id_fk");
        share.HasOne<ProjectDirectory>().WithMany().HasForeignKey(s => s.DirectoryId)
            .OnDelete(DeleteBehavior.Cascade).HasConstraintName("share_directories_directories_id_fk");

        // The primary key starts with the user, so it does not help to find everyone with access to a directory
        share.HasIndex(s => s.DirectoryId).HasDatabaseName("idx_share_directories_directory");
    }
}
