using FicsitTogether.Database.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FicsitTogether.Database.Configuration;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> user)
    {
        user.ToTable("users");
        user.HasKey(u => u.Id).HasName("users_pk");
        user.HasAlternateKey(u => u.Username).HasName("users_pk_2");
        user.HasAlternateKey(u => u.Auth0Id).HasName("users_pk_3");

        user.Property(u => u.Id).HasColumnName("id").ValueGeneratedNever();
        user.Property(u => u.Username).HasColumnName("username");
        user.Property(u => u.Auth0Id).HasColumnName("auth0_id");
        user.Property(u => u.RootDirectoryId).HasColumnName("root_directory");
        user.Property(u => u.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
    }
}
