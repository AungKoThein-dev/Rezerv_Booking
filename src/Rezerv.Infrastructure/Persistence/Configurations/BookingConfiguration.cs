using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rezerv.Domain.Entities;

namespace Rezerv.Infrastructure.Persistence.Configurations;

public class BookingConfiguration
    : IEntityTypeConfiguration<Booking>
{
    public void Configure(EntityTypeBuilder<Booking> builder)
    {
        builder.ToTable("bookings");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Status)
            .IsRequired();

        builder.Property(x => x.BookedAt)
            .IsRequired();

        builder.Property(x => x.CreditRefunded)
            .IsRequired();

        builder.HasIndex(x => new
        {
            x.UserId,
            x.ScheduleId,
            x.Status
        });

        builder.HasIndex(x => new
        {
            x.ScheduleId,
            x.Status
        });

        builder.HasIndex(x => new
        {
            x.UserId,
            x.BookedAt
        });

        builder.HasOne(x => x.User)
            .WithMany(x => x.Bookings)
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Schedule)
            .WithMany(x => x.Bookings)
            .HasForeignKey(x => x.ScheduleId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.UserPackage)
            .WithMany(x => x.Bookings)
            .HasForeignKey(x => x.UserPackageId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}