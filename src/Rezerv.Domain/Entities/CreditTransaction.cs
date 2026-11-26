using Rezerv.Domain.Enums;

namespace Rezerv.Domain.Entities;

public class CreditTransaction
{
    public int Id { get; set; }

    public int UserPackageId { get; set; }

    public int? BookingId { get; set; }

    public CreditTransactionType Type { get; set; }

    public int Amount { get; set; }

    public DateTime CreatedAt { get; set; }

    public UserPackage UserPackage { get; set; } = null!;

    public Booking? Booking { get; set; }
}