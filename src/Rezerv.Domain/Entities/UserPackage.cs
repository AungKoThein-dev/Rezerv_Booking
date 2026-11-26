namespace Rezerv.Domain.Entities;

public class UserPackage
{
    public int Id { get; set; }

    public int UserId { get; set; }

    public int BusinessId { get; set; }

    public int PackageDefinitionId { get; set; }

    public int TotalCredits { get; set; }

    public int RemainingCredits { get; set; }

    public DateTime ExpiresAt { get; set; }

    public int Version { get; set; }

    public User User { get; set; } = null!;

    public Business Business { get; set; } = null!;

    public PackageDefinition PackageDefinition { get; set; } = null!;

    public ICollection<Booking> Bookings { get; set; }
        = new List<Booking>();

    public ICollection<CreditTransaction> CreditTransactions { get; set; }
        = new List<CreditTransaction>();
}