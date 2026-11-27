using Microsoft.EntityFrameworkCore;
using Rezerv.Application.Common.Interfaces;
using Rezerv.Application.Common.Models;
using Rezerv.Application.Services.Interfaces;
using Rezerv.Domain.Entities;
using Rezerv.Domain.Enums;
using Rezerv.Infrastructure.Persistence;
using StackExchange.Redis;

namespace Rezerv.Infrastructure.Services.Implementations;

public class BookingService : IBookingService
{
    private readonly RezervDbContext _context;
    private readonly IDistributedLockService _lockService;
    private readonly IConnectionMultiplexer _redis;

    public BookingService(
        RezervDbContext context,
        IDistributedLockService lockService,
        IConnectionMultiplexer redis)
    {
        _context = context;
        _lockService = lockService;
        _redis = redis;
    }

    public async Task<ServiceResult<int>> BookClassAsync(BookClassRequest request)
    {
        // 1. ACQUIRE REDIS DISTRIBUTED LOCK
        var lockResource = $"schedule:booking:{request.ScheduleId}";
        using var lockHandle = await _lockService.AcquireLockAsync(
            lockResource,
            expiry: TimeSpan.FromSeconds(10),
            waitTime: TimeSpan.FromSeconds(5));

        if (lockHandle == null)
            return ServiceResult<int>.Fail("System is busy processing other bookings for this class. Please try again.");

        // 2. FETCH DATA
        var schedule = await _context.TimetableSchedules.FirstOrDefaultAsync(s => s.Id == request.ScheduleId);
        if (schedule == null) return ServiceResult<int>.Fail("Timetable schedule not found.");

        var userPackage = await _context.UserPackages.FirstOrDefaultAsync(p => p.Id == request.UserPackageId && p.UserId == request.UserId);
        if (userPackage == null) return ServiceResult<int>.Fail("User package not found.");

        // 3. VALIDATE BUSINESS RULES
        if (userPackage.ExpiresAt < DateTime.UtcNow)
            return ServiceResult<int>.Fail("Package has expired.");
        if (userPackage.RemainingCredits < 1)
            return ServiceResult<int>.Fail("Insufficient credits.");
        if (userPackage.BusinessId != schedule.BusinessId)
            return ServiceResult<int>.Fail("Package does not belong to the same business as the schedule.");
        if (schedule.BookedCount >= schedule.Capacity)
            return ServiceResult<int>.Fail("Timetable schedule is full. Please join the waitlist.");

        // 4. CHECK OVERLAPPING BOOKINGS
        var hasOverlap = await _context.Bookings
            .Include(b => b.Schedule)
            .AnyAsync(b => b.UserId == request.UserId
                && b.Status == BookingStatus.Confirmed
                && b.Schedule.StartTime < schedule.EndTime
                && b.Schedule.EndTime > schedule.StartTime);

        if (hasOverlap)
            return ServiceResult<int>.Fail("You have an overlapping booking for this time.");

        // 5. EXECUTE BOOKING (Deduct credit, increment slot, create record)
        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            userPackage.RemainingCredits -= 1;
            schedule.BookedCount += 1;
            schedule.Version += 1; // Optimistic concurrency

            var booking = new Booking
            {
                UserId = request.UserId,
                ScheduleId = request.ScheduleId,
                UserPackageId = request.UserPackageId,
                Status = BookingStatus.Confirmed,
                BookedAt = DateTime.UtcNow
            };
            _context.Bookings.Add(booking);
            
            await _context.SaveChangesAsync();

            _context.CreditTransactions.Add(new CreditTransaction
            {
                UserPackageId = request.UserPackageId,
                BookingId = booking.Id,
                Type = CreditTransactionType.Deduction,
                Amount = -1,
                CreatedAt = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            // 6. INVALIDATE CACHE
            await InvalidateTimetableCache(schedule.BusinessId, schedule.StartTime);

            return ServiceResult<int>.Ok(booking.Id);
        }
        catch (Exception)
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<ServiceResult<bool>> CancelBookingAsync(CancelBookingRequest request)
    {
        var booking = await _context.Bookings
            .Include(b => b.Schedule)
            .FirstOrDefaultAsync(b => b.Id == request.BookingId && b.UserId == request.UserId);

        if (booking == null) return ServiceResult<bool>.Fail("Booking not found.");
        if (booking.Status != BookingStatus.Confirmed) return ServiceResult<bool>.Fail("Only confirmed bookings can be cancelled.");

        var timeUntilClass = booking.Schedule.StartTime - DateTime.UtcNow;
        bool isEligibleForRefund = timeUntilClass.TotalHours > 4;

        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            booking.Status = BookingStatus.Cancelled;
            booking.CancelledAt = DateTime.UtcNow;

            var schedule = booking.Schedule;
            schedule.BookedCount -= 1;
            schedule.Version += 1;

            if (isEligibleForRefund)
            {
                booking.CreditRefunded = true;
                var userPackage = await _context.UserPackages.FindAsync(booking.UserPackageId);
                if (userPackage != null)
                {
                    userPackage.RemainingCredits += 1;
                    _context.CreditTransactions.Add(new CreditTransaction
                    {
                        UserPackageId = userPackage.Id,
                        BookingId = booking.Id,
                        Type = CreditTransactionType.Refund,
                        Amount = 1,
                        CreatedAt = DateTime.UtcNow
                    });
                }
            }

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            await InvalidateTimetableCache(schedule.BusinessId, schedule.StartTime);

            return ServiceResult<bool>.Ok(isEligibleForRefund);
        }
        catch (Exception)
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<ServiceResult<int>> JoinWaitlistAsync(JoinWaitlistRequest request)
    {
        var schedule = await _context.TimetableSchedules.FindAsync(request.ScheduleId);
        if (schedule == null) return ServiceResult<int>.Fail("Schedule not found.");

        if (schedule.BookedCount < schedule.Capacity)
            return ServiceResult<int>.Fail("Schedule is not full. You can book directly.");

        var alreadyInWaitlist = await _context.WaitlistEntries
            .AnyAsync(w => w.UserId == request.UserId && w.ScheduleId == request.ScheduleId && w.Status == WaitlistStatus.Waiting);
        if (alreadyInWaitlist) return ServiceResult<int>.Fail("Already in waitlist.");

        // 3. NEW: Validate Package (Credits, Expiry, Business Match)
        var userPackage = await _context.UserPackages
            .FirstOrDefaultAsync(p => p.Id == request.UserPackageId && p.UserId == request.UserId);

        if (userPackage == null)
            return ServiceResult<int>.Fail("User package not found.");
        if (userPackage.ExpiresAt < DateTime.UtcNow)
            return ServiceResult<int>.Fail("Package has expired.");
        if (userPackage.RemainingCredits < 1)
            return ServiceResult<int>.Fail("Insufficient credits to join waitlist.");
        if (userPackage.BusinessId != schedule.BusinessId)
            return ServiceResult<int>.Fail("Package does not belong to the same business as the schedule.");

        var entry = new WaitlistEntry
        {
            UserId = request.UserId,
            ScheduleId = request.ScheduleId,
            Status = WaitlistStatus.Waiting,
            CreatedAt = DateTime.UtcNow
        };
        _context.WaitlistEntries.Add(entry);
        await _context.SaveChangesAsync();

        return ServiceResult<int>.Ok(entry.Id);
    }

    // --- HELPER METHODS ---

    private async Task InvalidateTimetableCache(int businessId, DateTime date)
    {
        var db = _redis.GetDatabase();
        var cacheKey = $"timetable:{businessId}:{date:yyyy-MM-dd}";
        await db.KeyDeleteAsync(cacheKey);

        var allKey = $"timetable:0:all";
        await db.KeyDeleteAsync(allKey);
    }

    private async Task PromoteFromWaitlistAsync(int scheduleId)
    {
        var nextInLine = await _context.WaitlistEntries
            .Where(w => w.ScheduleId == scheduleId && w.Status == WaitlistStatus.Waiting)
            .OrderBy(w => w.CreatedAt)
            .FirstOrDefaultAsync();

        if (nextInLine == null) return;

        var schedule = await _context.TimetableSchedules.FindAsync(scheduleId);
        if (schedule == null || schedule.BookedCount >= schedule.Capacity) return;

        // Note: For a production system, we'd need to find the user's valid package.
        // For this assessment, we assume the first available package is used.
        var userPackage = await _context.UserPackages
            .Where(p => p.UserId == nextInLine.UserId && p.BusinessId == schedule.BusinessId && p.RemainingCredits > 0 && p.ExpiresAt > DateTime.UtcNow)
            .FirstOrDefaultAsync();

        if (userPackage == null) return; // Cannot promote if no valid package

        // Deduct credit and create booking
        userPackage.RemainingCredits -= 1;
        schedule.BookedCount += 1;
        schedule.Version += 1;

        nextInLine.Status = WaitlistStatus.Promoted;
        nextInLine.ProcessedAt = DateTime.UtcNow;

        var booking = new Booking
        {
            UserId = nextInLine.UserId,
            ScheduleId = scheduleId,
            UserPackageId = userPackage.Id,
            Status = BookingStatus.Confirmed,
            BookedAt = DateTime.UtcNow
        };
        _context.Bookings.Add(booking);

        // 1. Save to generate the Booking.Id
        await _context.SaveChangesAsync();

        _context.CreditTransactions.Add(new CreditTransaction
        {
            UserPackageId = userPackage.Id,
            BookingId = booking.Id,
            Type = CreditTransactionType.Deduction,
            Amount = -1,
            CreatedAt = DateTime.UtcNow
        });

        // 3. Save the transaction
        await _context.SaveChangesAsync();
    }
}