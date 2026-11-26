using Microsoft.EntityFrameworkCore;
using Rezerv.Domain.Entities;

namespace Rezerv.Infrastructure.Persistence;

public class RezervDbContext : DbContext
{
    public RezervDbContext(
        DbContextOptions<RezervDbContext> options)
        : base(options)
    {
    }

    public DbSet<Business> Businesses => Set<Business>();

    public DbSet<User> Users => Set<User>();

    public DbSet<PackageDefinition> PackageDefinitions =>
        Set<PackageDefinition>();

    public DbSet<UserPackage> UserPackages =>
        Set<UserPackage>();

    public DbSet<TimetableSchedule> TimetableSchedules =>
        Set<TimetableSchedule>();

    public DbSet<Booking> Bookings =>
        Set<Booking>();

    public DbSet<WaitlistEntry> WaitlistEntries =>
        Set<WaitlistEntry>();

    public DbSet<CreditTransaction> CreditTransactions =>
        Set<CreditTransaction>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(RezervDbContext).Assembly);

        base.OnModelCreating(modelBuilder);
    }
}