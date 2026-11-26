using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rezerv.Domain.Entities;

namespace Rezerv.Infrastructure.Persistence.Configurations;

public class TimetableScheduleConfiguration
    : IEntityTypeConfiguration<TimetableSchedule>
{
    public void Configure(EntityTypeBuilder<TimetableSchedule> builder)
    {
        builder.ToTable("timetable_schedules");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.ClassName)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(x => x.InstructorName)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(x => x.StartTime)
            .IsRequired();

        builder.Property(x => x.EndTime)
            .IsRequired();

        builder.Property(x => x.Capacity)
            .IsRequired();

        builder.Property(x => x.BookedCount)
            .IsRequired();

        builder.Property(x => x.Version)
            .IsConcurrencyToken();

        builder.HasIndex(x => new
        {
            x.BusinessId,
            x.StartTime
        });

        builder.HasIndex(x => new
        {
            x.BusinessId,
            x.EndTime
        });

        builder.HasOne(x => x.Business)
            .WithMany(x => x.TimetableSchedules)
            .HasForeignKey(x => x.BusinessId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}