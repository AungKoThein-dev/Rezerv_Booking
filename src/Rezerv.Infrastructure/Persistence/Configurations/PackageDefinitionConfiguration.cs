using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rezerv.Domain.Entities;

namespace Rezerv.Infrastructure.Persistence.Configurations;

public class PackageDefinitionConfiguration
    : IEntityTypeConfiguration<PackageDefinition>
{
    public void Configure(EntityTypeBuilder<PackageDefinition> builder)
    {
        builder.ToTable("package_definitions");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(x => x.Credits)
            .IsRequired();

        builder.Property(x => x.ValidityDays)
            .IsRequired();

        builder.Property(x => x.Price)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.HasIndex(x => x.BusinessId);

        builder.HasOne(x => x.Business)
            .WithMany(x => x.PackageDefinitions)
            .HasForeignKey(x => x.BusinessId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}