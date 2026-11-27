using Microsoft.EntityFrameworkCore;
using Moq;
using Rezerv.Application.Common.Interfaces;
using Rezerv.Application.Common.Models;
using Rezerv.Domain.Entities;
using Rezerv.Domain.Enums;
using Rezerv.Infrastructure.Persistence;
using Rezerv.Infrastructure.Services.Implementations;
using StackExchange.Redis;

namespace Rezerv.UnitTests.Services;

public class BookingServiceTests
{
    private readonly RezervDbContext _context;
    private readonly Mock<IDistributedLockService> _mockLockService;
    private readonly Mock<IConnectionMultiplexer> _mockRedis;
    private readonly BookingService _bookingService;

    public BookingServiceTests()
    {
        var options = new DbContextOptionsBuilder<RezervDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .ConfigureWarnings(x => x.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        _context = new RezervDbContext(options);

        _mockLockService = new Mock<IDistributedLockService>();
        _mockLockService.Setup(x => x.AcquireLockAsync(It.IsAny<string>(), It.IsAny<TimeSpan>(), It.IsAny<TimeSpan>()))
            .ReturnsAsync(new Mock<IDisposable>().Object);

        _mockRedis = new Mock<IConnectionMultiplexer>();
        var mockDatabase = new Mock<IDatabase>();

        // Setup KeyDeleteAsync to return true (doesn't matter, just needs to not be null)
        mockDatabase.Setup(x => x.KeyDeleteAsync(It.IsAny<RedisKey>(), It.IsAny<CommandFlags>()))
                    .ReturnsAsync(true);

        // When GetDatabase is called, return the mock database
        _mockRedis.Setup(x => x.GetDatabase(It.IsAny<int>(), It.IsAny<object>()))
                  .Returns(mockDatabase.Object);

        _bookingService = new BookingService(_context, _mockLockService.Object, _mockRedis.Object);
    }

    // 1. EXPIRED PACKAGE
    [Fact]
    public async Task BookClassAsync_ShouldFail_WhenPackageIsExpired()
    {
        var schedule = new TimetableSchedule { Id = 1, BusinessId = 1, Capacity = 10, BookedCount = 5, StartTime = DateTime.UtcNow.AddDays(1), EndTime = DateTime.UtcNow.AddDays(1).AddHours(1) };
        var expiredPackage = new UserPackage { Id = 1, UserId = 1, BusinessId = 1, RemainingCredits = 5, ExpiresAt = DateTime.UtcNow.AddDays(-1) };

        _context.TimetableSchedules.Add(schedule);
        _context.UserPackages.Add(expiredPackage);
        await _context.SaveChangesAsync();

        var result = await _bookingService.BookClassAsync(new BookClassRequest { UserId = 1, ScheduleId = 1, UserPackageId = 1 });

        Assert.False(result.IsSuccess);
        Assert.Contains("expired", result.ErrorMessage);
    }

    // 2. INSUFFICIENT CREDITS
    [Fact]
    public async Task BookClassAsync_ShouldFail_WhenInsufficientCredits()
    {
        var schedule = new TimetableSchedule { Id = 1, BusinessId = 1, Capacity = 10, BookedCount = 5, StartTime = DateTime.UtcNow.AddDays(1), EndTime = DateTime.UtcNow.AddDays(1).AddHours(1) };
        var emptyPackage = new UserPackage { Id = 1, UserId = 1, BusinessId = 1, RemainingCredits = 0, ExpiresAt = DateTime.UtcNow.AddDays(1) };

        _context.TimetableSchedules.Add(schedule);
        _context.UserPackages.Add(emptyPackage);
        await _context.SaveChangesAsync();

        var result = await _bookingService.BookClassAsync(new BookClassRequest { UserId = 1, ScheduleId = 1, UserPackageId = 1 });

        Assert.False(result.IsSuccess);
        Assert.Contains("Insufficient credits", result.ErrorMessage);
    }

    // 3. WRONG BUSINESS PACKAGE
    [Fact]
    public async Task BookClassAsync_ShouldFail_WhenPackageBusinessDoesNotMatchSchedule()
    {
        // Schedule is for Business 1, but Package is for Business 2
        var schedule = new TimetableSchedule { Id = 1, BusinessId = 1, Capacity = 10, BookedCount = 5, StartTime = DateTime.UtcNow.AddDays(1), EndTime = DateTime.UtcNow.AddDays(1).AddHours(1) };
        var wrongBusinessPackage = new UserPackage { Id = 1, UserId = 1, BusinessId = 2, RemainingCredits = 5, ExpiresAt = DateTime.UtcNow.AddDays(1) };

        _context.TimetableSchedules.Add(schedule);
        _context.UserPackages.Add(wrongBusinessPackage);
        await _context.SaveChangesAsync();

        var result = await _bookingService.BookClassAsync(new BookClassRequest { UserId = 1, ScheduleId = 1, UserPackageId = 1 });

        Assert.False(result.IsSuccess);
        Assert.Contains("does not belong to the same business", result.ErrorMessage);
    }

    // 4. OVERLAPPING SCHEDULES
    [Fact]
    public async Task BookClassAsync_ShouldFail_WhenUserHasOverlappingBooking()
    {
        var schedule1 = new TimetableSchedule { Id = 1, BusinessId = 1, Capacity = 10, BookedCount = 5, StartTime = DateTime.UtcNow.AddDays(1), EndTime = DateTime.UtcNow.AddDays(1).AddHours(1) };
        var schedule2 = new TimetableSchedule { Id = 2, BusinessId = 1, Capacity = 10, BookedCount = 5, StartTime = DateTime.UtcNow.AddDays(1).AddMinutes(30), EndTime = DateTime.UtcNow.AddDays(1).AddHours(2) }; // Overlaps!

        var validPackage = new UserPackage { Id = 1, UserId = 1, BusinessId = 1, RemainingCredits = 5, ExpiresAt = DateTime.UtcNow.AddDays(1) };
        var existingBooking = new Booking { Id = 1, UserId = 1, ScheduleId = 1, Status = BookingStatus.Confirmed };

        _context.TimetableSchedules.AddRange(schedule1, schedule2);
        _context.UserPackages.Add(validPackage);
        _context.Bookings.Add(existingBooking);
        await _context.SaveChangesAsync();

        // Try to book Schedule 2
        var result = await _bookingService.BookClassAsync(new BookClassRequest { UserId = 1, ScheduleId = 2, UserPackageId = 1 });

        Assert.False(result.IsSuccess);
        Assert.Contains("overlapping booking", result.ErrorMessage);
    }

    // 6. FULL TIMETABLE SCHEDULE
    [Fact]
    public async Task BookClassAsync_ShouldFail_WhenScheduleIsFull()
    {
        var fullSchedule = new TimetableSchedule { Id = 1, BusinessId = 1, Capacity = 10, BookedCount = 10, StartTime = DateTime.UtcNow.AddDays(1), EndTime = DateTime.UtcNow.AddDays(1).AddHours(1) };
        var validPackage = new UserPackage { Id = 1, UserId = 1, BusinessId = 1, RemainingCredits = 5, ExpiresAt = DateTime.UtcNow.AddDays(1) };

        _context.TimetableSchedules.Add(fullSchedule);
        _context.UserPackages.Add(validPackage);
        await _context.SaveChangesAsync();

        var result = await _bookingService.BookClassAsync(new BookClassRequest { UserId = 1, ScheduleId = 1, UserPackageId = 1 });

        Assert.False(result.IsSuccess);
        Assert.Contains("full", result.ErrorMessage);
    }

    // 8. LATE CANCELLATION (NO REFUND)
    [Fact]
    public async Task CancelBookingAsync_ShouldNotRefund_WhenCancelledWithin4Hours()
    {
        // Schedule starts in 2 hours (late cancellation)
        var schedule = new TimetableSchedule { Id = 1, BusinessId = 1, Capacity = 10, BookedCount = 1, StartTime = DateTime.UtcNow.AddHours(2), EndTime = DateTime.UtcNow.AddHours(3) };
        var validPackage = new UserPackage { Id = 1, UserId = 1, BusinessId = 1, RemainingCredits = 4, ExpiresAt = DateTime.UtcNow.AddDays(1) };
        var booking = new Booking { Id = 1, UserId = 1, ScheduleId = 1, UserPackageId = 1, Status = BookingStatus.Confirmed };

        _context.TimetableSchedules.Add(schedule);
        _context.UserPackages.Add(validPackage);
        _context.Bookings.Add(booking);
        await _context.SaveChangesAsync();

        var result = await _bookingService.CancelBookingAsync(new CancelBookingRequest { UserId = 1, BookingId = 1 });

        Assert.True(result.IsSuccess);
        Assert.False(result.Data); // Data is "isEligibleForRefund", which should be false

        var updatedPackage = await _context.UserPackages.FindAsync(1);
        Assert.Equal(4, updatedPackage!.RemainingCredits); // Credits should NOT increase
    }

    // 7. JOIN WAITLIST (When Schedule is full)
    [Fact]
    public async Task JoinWaitlistAsync_ShouldSucceed_WhenScheduleIsFull()
    {
        var fullSchedule = new TimetableSchedule { Id = 1, BusinessId = 1, Capacity = 10, BookedCount = 10, StartTime = DateTime.UtcNow.AddDays(1), EndTime = DateTime.UtcNow.AddDays(1).AddHours(1) };
        var validPackage = new UserPackage { Id = 1, UserId = 1, BusinessId = 1, RemainingCredits = 5, ExpiresAt = DateTime.UtcNow.AddDays(1) };

        _context.TimetableSchedules.Add(fullSchedule);
        _context.UserPackages.Add(validPackage);
        await _context.SaveChangesAsync();

        var result = await _bookingService.JoinWaitlistAsync(new JoinWaitlistRequest { UserId = 1, ScheduleId = 1, UserPackageId = 1 });

        Assert.True(result.IsSuccess);
        var waitlistEntry = await _context.WaitlistEntries.FirstOrDefaultAsync();
        Assert.NotNull(waitlistEntry);
        Assert.Equal(WaitlistStatus.Waiting, waitlistEntry.Status);
    }
}