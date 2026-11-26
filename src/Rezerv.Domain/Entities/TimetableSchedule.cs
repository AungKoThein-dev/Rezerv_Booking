namespace Rezerv.Domain.Entities;

public class TimetableSchedule
{
    public int Id { get; set; }

    public int BusinessId { get; set; }

    public string ClassName { get; set; } = string.Empty;

    public string InstructorName { get; set; } = string.Empty;

    public DateTime StartTime { get; set; }

    public DateTime EndTime { get; set; }

    public int Capacity { get; set; }

    public int BookedCount { get; set; }

    public int Version { get; set; }

    public Business Business { get; set; } = null!;

    public ICollection<Booking> Bookings { get; set; }
        = new List<Booking>();

    public ICollection<WaitlistEntry> WaitlistEntries { get; set; }
        = new List<WaitlistEntry>();
}