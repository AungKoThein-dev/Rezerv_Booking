using Microsoft.EntityFrameworkCore;
using Rezerv.Domain.Entities;
using Rezerv.Domain.Enums;

namespace Rezerv.Infrastructure.Persistence.Seed;

public static class ApplicationDbContextSeed
{
    public static async Task SeedAsync(RezervDbContext context)
    {
        if (await context.Businesses.AnyAsync()) return; // Already seeded

        // 1. Seed Businesses
        var businessA = new Business { Name = "Rezerv Fitness" };
        var businessB = new Business { Name = "Zen Yoga Studio" };
        context.Businesses.AddRange(businessA, businessB);
        await context.SaveChangesAsync();

        // 2. Seed Package Definitions
        var pkgDefA = new PackageDefinition { BusinessId = businessA.Id, Name = "10 Class Pass", Credits = 10, ValidityDays = 30, Price = 100 };
        var pkgDefB = new PackageDefinition { BusinessId = businessB.Id, Name = "5 Yoga Pass", Credits = 5, ValidityDays = 15, Price = 60 };
        context.PackageDefinitions.AddRange(pkgDefA, pkgDefB);
        await context.SaveChangesAsync();

        // 3. Seed Users
        var users = new List<User>();
        for (int i = 1; i <= 10; i++)
        {
            users.Add(new User { Name = $"User {i}", Email = $"user{i}@example.com" });
        }
        context.Users.AddRange(users);
        await context.SaveChangesAsync();

        // 4. Seed User Packages (Assigning packages to users)
        var userPackages = new List<UserPackage>
        {
            // User 1: Valid package for Business A
            new UserPackage { UserId = users[0].Id, BusinessId = businessA.Id, PackageDefinitionId = pkgDefA.Id, TotalCredits = 10, RemainingCredits = 10, ExpiresAt = DateTime.UtcNow.AddDays(30) },
            // User 2: Expired package for Business A
            new UserPackage { UserId = users[1].Id, BusinessId = businessA.Id, PackageDefinitionId = pkgDefA.Id, TotalCredits = 10, RemainingCredits = 5, ExpiresAt = DateTime.UtcNow.AddDays(-1) },
            // User 3: Insufficient credits for Business A
            new UserPackage { UserId = users[2].Id, BusinessId = businessA.Id, PackageDefinitionId = pkgDefA.Id, TotalCredits = 10, RemainingCredits = 0, ExpiresAt = DateTime.UtcNow.AddDays(30) },
            // User 4: Valid package for Business B (Wrong business test)
            new UserPackage { UserId = users[3].Id, BusinessId = businessB.Id, PackageDefinitionId = pkgDefB.Id, TotalCredits = 5, RemainingCredits = 5, ExpiresAt = DateTime.UtcNow.AddDays(30) }
        };
        context.UserPackages.AddRange(userPackages);
        await context.SaveChangesAsync();

        // 5. Seed Timetable Schedules
        var schedules = new List<TimetableSchedule>
        {
            // Available schedules for Business A
            new TimetableSchedule { BusinessId = businessA.Id, ClassName = "Morning Yoga", InstructorName = "John Doe", StartTime = DateTime.UtcNow.AddDays(1).Date.AddHours(10), EndTime = DateTime.UtcNow.AddDays(1).Date.AddHours(11), Capacity = 15, BookedCount = 12 },
            new TimetableSchedule { BusinessId = businessA.Id, ClassName = "HIIT Blast", InstructorName = "Jane Smith", StartTime = DateTime.UtcNow.AddDays(1).Date.AddHours(14), EndTime = DateTime.UtcNow.AddDays(1).Date.AddHours(15), Capacity = 10, BookedCount = 10 }, // FULL (Waitlist scenario)
            
            // Available schedules for Business B
            new TimetableSchedule { BusinessId = businessB.Id, ClassName = "Evening Vinyasa", InstructorName = "Alice Wonder", StartTime = DateTime.UtcNow.AddDays(2).Date.AddHours(18), EndTime = DateTime.UtcNow.AddDays(2).Date.AddHours(19), Capacity = 20, BookedCount = 5 },
            // Add 7 more random schedules here to meet the "10 schedules" requirement...
        };

        // (Generate 6 more schedules to reach 10)
        for (int i = 0; i < 6; i++)
        {
            schedules.Add(new TimetableSchedule { BusinessId = i % 2 == 0 ? businessA.Id : businessB.Id, ClassName = $"Class {i + 3}", InstructorName = $"Instructor {i}", StartTime = DateTime.UtcNow.AddDays(3).Date.AddHours(9 + i), EndTime = DateTime.UtcNow.AddDays(3).Date.AddHours(10 + i), Capacity = 10, BookedCount = 0 });
        }

        context.TimetableSchedules.AddRange(schedules);
        await context.SaveChangesAsync();

        // 6. Seed a Waitlist Entry (For the FULL HIIT Blast class)
        var fullSchedule = schedules.First(s => s.ClassName == "HIIT Blast");
        var waitlistEntry = new WaitlistEntry
        {
            UserId = users[4].Id,
            ScheduleId = fullSchedule.Id,
            Status = WaitlistStatus.Waiting,
            CreatedAt = DateTime.UtcNow
        };
        context.WaitlistEntries.Add(waitlistEntry);
        await context.SaveChangesAsync();
    }
}