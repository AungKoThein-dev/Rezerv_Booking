namespace Rezerv.Application.Common.Models;

public class PackageDto
{
    public int Id { get; set; }
    public int BusinessId { get; set; }
    public string BusinessName { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Credits { get; set; }
    public int ValidityDays { get; set; }
    public decimal Price { get; set; }
}