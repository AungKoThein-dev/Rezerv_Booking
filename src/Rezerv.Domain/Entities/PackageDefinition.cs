namespace Rezerv.Domain.Entities;

public class PackageDefinition
{
    public int Id { get; set; }

    public int BusinessId { get; set; }

    public string Name { get; set; } = string.Empty;

    public int Credits { get; set; }

    public int ValidityDays { get; set; }

    public decimal Price { get; set; }

    public Business Business { get; set; } = null!;

    public ICollection<UserPackage> UserPackages { get; set; }
        = new List<UserPackage>();
}