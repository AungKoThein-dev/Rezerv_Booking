using Microsoft.EntityFrameworkCore;
using Rezerv.Domain.Entities;
using Rezerv.Domain.Enums;

namespace Rezerv.Infrastructure.Persistence.Seed;

public static class ApplicationDbContextSeed
{
    public static async Task SeedAsync(RezervDbContext context)
    {
        if (await context.Businesses.AnyAsync()) return;

        // 1. Businesses
        var businessA = new Business { Name = "Rezerv Fitness" };
        var businessB = new Business { Name = "Zen Yoga Studio" };
        context.Businesses.AddRange(businessA, businessB);
        await context.SaveChangesAsync();

        // 2. Package Definitions
        var pkgDefA = new PackageDefinition { BusinessId = businessA.Id, Name = "10 Class Pass", Credits = 10, ValidityDays = 30, Price = 100 };
        var pkgDefB = new PackageDefinition { BusinessId = businessB.Id, Name = "5 Yoga Pass", Credits = 5, ValidityDays = 15, Price = 60 };
        context.PackageDefinitions.AddRange(pkgDefA, pkgDefB);
        await context.SaveChangesAsync();

        // 3. Users
        var users = new List<User>();
        for (int i = 1; i <= 10; i++) users.Add(new User { Name = $"User {i}", Email = $"user{i}@example.com" });
        context.Users.AddRange(users);
        await context.SaveChangesAsync();

        // 4. User Packages
        var userPackages = new List<UserPackage>
    {
        // User 1: Valid package for Business A (Use this for happy path)
        new UserPackage { UserId = users[0].Id, BusinessId = businessA.Id, PackageDefinitionId = pkgDefA.Id, TotalCredits = 10, RemainingCredits = 10, ExpiresAt = DateTime.UtcNow.AddDays(30) },
        // User 2: Expired package for Business A (Edge case)
        new UserPackage { UserId = users[1].Id, BusinessId = businessA.Id, PackageDefinitionId = pkgDefA.Id, TotalCredits = 10, RemainingCredits = 5, ExpiresAt = DateTime.UtcNow.AddDays(-1) },
        // User 3: Insufficient credits (Edge case)
        new UserPackage { UserId = users[2].Id, BusinessId = businessA.Id, PackageDefinitionId = pkgDefA.Id, TotalCredits = 10, RemainingCredits = 0, ExpiresAt = DateTime.UtcNow.AddDays(30) },
        // User 4: Wrong business package (Edge case)
        new UserPackage { UserId = users[3].Id, BusinessId = businessB.Id, PackageDefinitionId = pkgDefB.Id, TotalCredits = 5, RemainingCredits = 5, ExpiresAt = DateTime.UtcNow.AddDays(30) },
        // User 5: Valid package for Waitlist test
        new UserPackage { UserId = users[4].Id, BusinessId = businessA.Id, PackageDefinitionId = pkgDefA.Id, TotalCredits = 10, RemainingCredits = 10, ExpiresAt = DateTime.UtcNow.AddDays(30) }
    };
        context.UserPackages.AddRange(userPackages);
        await context.SaveChangesAsync();

        // 5. Timetable Schedules
        var schedules = new List<TimetableSchedule>
    {
        // Schedule 1: Normal Available Class (Business A)
        new TimetableSchedule { BusinessId = businessA.Id, ClassName = "Morning Yoga", InstructorName = "John Doe", StartTime = DateTime.UtcNow.AddDays(1).Date.AddHours(10), EndTime = DateTime.UtcNow.AddDays(1).Date.AddHours(11), Capacity = 15, BookedCount = 12 },
        
        // Schedule 2: OVERLAPPING with Schedule 1 (Business A) - 10:30 AM start
        new TimetableSchedule { BusinessId = businessA.Id, ClassName = "Overlap Pilates", InstructorName = "Jane Smith", StartTime = DateTime.UtcNow.AddDays(1).Date.AddHours(10).AddMinutes(30), EndTime = DateTime.UtcNow.AddDays(1).Date.AddHours(11).AddMinutes(30), Capacity = 15, BookedCount = 5 },
        
        // Schedule 3: FULL Class (Business A) - For Waitlist testing
        new TimetableSchedule { BusinessId = businessA.Id, ClassName = "HIIT Blast", InstructorName = "Mike Johnson", StartTime = DateTime.UtcNow.AddDays(2).Date.AddHours(14), EndTime = DateTime.UtcNow.AddDays(2).Date.AddHours(15), Capacity = 10, BookedCount = 10 }, 
        
        // Schedule 4: Class starting in 2 hours (Business A) - For Late Cancellation testing
        new TimetableSchedule { BusinessId = businessA.Id, ClassName = "Late Cancel Test", InstructorName = "Sarah Lee", StartTime = DateTime.UtcNow.AddHours(2), EndTime = DateTime.UtcNow.AddHours(3), Capacity = 10, BookedCount = 1 },
        
        // Schedule 5: Business B Class
        new TimetableSchedule { BusinessId = businessB.Id, ClassName = "Evening Vinyasa", InstructorName = "Alice Wonder", StartTime = DateTime.UtcNow.AddDays(2).Date.AddHours(18), EndTime = DateTime.UtcNow.AddDays(2).Date.AddHours(19), Capacity = 20, BookedCount = 5 }
    };

        // Add 5 more random schedules to reach 10
        for (int i = 0; i < 5; i++)
        {
            schedules.Add(new TimetableSchedule { BusinessId = businessA.Id, ClassName = $"Filler Class {i}", InstructorName = $"Instructor {i}", StartTime = DateTime.UtcNow.AddDays(3).Date.AddHours(9 + i), EndTime = DateTime.UtcNow.AddDays(3).Date.AddHours(10 + i), Capacity = 10, BookedCount = 0 });
        }
        context.TimetableSchedules.AddRange(schedules);
        await context.SaveChangesAsync();

        // 6. WAITLIST SCENARIO
        // Create a confirmed booking for the FULL HIIT class using User 1
        var fullSchedule = schedules.First(s => s.ClassName == "HIIT Blast");
        var existingBooking = new Booking
        {
            UserId = users[0].Id,
            ScheduleId = fullSchedule.Id,
            UserPackageId = userPackages[0].Id,
            Status = BookingStatus.Confirmed,
            BookedAt = DateTime.UtcNow
        };
        context.Bookings.Add(existingBooking);

        // Add User 5 to the waitlist for the FULL HIIT class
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