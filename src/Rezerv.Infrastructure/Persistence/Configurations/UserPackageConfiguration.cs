using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rezerv.Domain.Entities;

namespace Rezerv.Infrastructure.Persistence.Configurations;

public class UserPackageConfiguration
    : IEntityTypeConfiguration<UserPackage>
{
    public void Configure(EntityTypeBuilder<UserPackage> builder)
    {
        builder.ToTable("user_packages");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.TotalCredits)
            .IsRequired();

        builder.Property(x => x.RemainingCredits)
            .IsRequired();

        builder.Property(x => x.ExpiresAt)
            .IsRequired();

        builder.Property(x => x.Version)
            .IsConcurrencyToken();

        builder.HasIndex(x => new
        {
            x.UserId,
            x.BusinessId
        });

        builder.HasIndex(x => new
        {
            x.UserId,
            x.ExpiresAt
        });

        builder.HasOne(x => x.User)
            .WithMany(x => x.UserPackages)
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Business)
            .WithMany(x => x.UserPackages)
            .HasForeignKey(x => x.BusinessId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.PackageDefinition)
            .WithMany(x => x.UserPackages)
            .HasForeignKey(x => x.PackageDefinitionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}