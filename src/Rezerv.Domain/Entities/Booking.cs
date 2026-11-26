using Rezerv.Domain.Enums;

namespace Rezerv.Domain.Entities;

public class Booking
{
    public int Id { get; set; }

    public int UserId { get; set; }

    public int ScheduleId { get; set; }

    public int UserPackageId { get; set; }

    public BookingStatus Status { get; set; }

    public DateTime BookedAt { get; set; }

    public DateTime? CancelledAt { get; set; }

    public bool CreditRefunded { get; set; }

    public User User { get; set; } = null!;

    public TimetableSchedule Schedule { get; set; } = null!;

    public UserPackage UserPackage { get; set; } = null!;

    public ICollection<CreditTransaction> CreditTransactions { get; set; }
        = new List<CreditTransaction>();
}