using Rezerv.Domain.Enums;

namespace Rezerv.Domain.Entities;

public class WaitlistEntry
{
    public int Id { get; set; }

    public int UserId { get; set; }

    public int ScheduleId { get; set; }

    public WaitlistStatus Status { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? ProcessedAt { get; set; }

    public User User { get; set; } = null!;

    public TimetableSchedule Schedule { get; set; } = null!;
}