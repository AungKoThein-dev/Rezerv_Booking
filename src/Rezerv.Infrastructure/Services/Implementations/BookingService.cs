using Microsoft.EntityFrameworkCore;
using Rezerv.Application.Common.Interfaces;
using Rezerv.Application.Common.Models;
using Rezerv.Application.Services;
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
        // 1. DOUBLE LOCK
        var userLockResource = $"lock:user:{request.UserId}";
        using var userLock = await _lockService.AcquireLockAsync(userLockResource, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(5));

        if (userLock == null)
            return ServiceResult<int>.Fail(ErrorCodes.Busy, "You have another request in progress. Please try again.");

        var scheduleLockResource = $"lock:schedule:{request.ScheduleId}";
        using var scheduleLock = await _lockService.AcquireLockAsync(scheduleLockResource, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(5));

        if (scheduleLock == null)
            return ServiceResult<int>.Fail(ErrorCodes.Busy, "System is busy processing other bookings for this class. Please try again.");

        var now = DateTime.UtcNow;

        // 2. FETCH AND VALIDATE
        var schedule = await _context.TimetableSchedules.FirstOrDefaultAsync(s => s.Id == request.ScheduleId);
        if (schedule == null) return ServiceResult<int>.Fail(ErrorCodes.NotFound, "Timetable schedule not found.");

        var userPackage = await _context.UserPackages.FirstOrDefaultAsync(p => p.Id == request.UserPackageId && p.UserId == request.UserId);
        if (userPackage == null) return ServiceResult<int>.Fail(ErrorCodes.NotFound, "User package not found.");

        if (now >= schedule.StartTime)
            return ServiceResult<int>.Fail(ErrorCodes.ClassStarted, "This class has already started.");

        var alreadyBooked = await _context.Bookings.AnyAsync(b => b.UserId == request.UserId && b.ScheduleId == request.ScheduleId && b.Status == BookingStatus.Confirmed);
        if (alreadyBooked)
            return ServiceResult<int>.Fail(ErrorCodes.AlreadyBooked, "You already have a booking for this class.");

        if (schedule.BookedCount >= schedule.Capacity)
            return ServiceResult<int>.Fail(ErrorCodes.ScheduleFull, "Timetable schedule is full. Please join the waitlist.");

        if (userPackage.BusinessId != schedule.BusinessId)
            return ServiceResult<int>.Fail(ErrorCodes.BusinessMismatch, "Package does not belong to the same business as the schedule.");

        if (userPackage.ExpiresAt < now)
            return ServiceResult<int>.Fail(ErrorCodes.PackageExpired, "Package has expired.");

        if (userPackage.RemainingCredits < 1)
            return ServiceResult<int>.Fail(ErrorCodes.InsufficientCredits, "Insufficient credits.");

        // Overlap
        var hasOverlap = await _context.Bookings
            .Include(b => b.Schedule)
            .AnyAsync(b => b.UserId == request.UserId
                && b.Status == BookingStatus.Confirmed
                && b.Schedule.StartTime < schedule.EndTime
                && b.Schedule.EndTime > schedule.StartTime);

        if (hasOverlap) return ServiceResult<int>.Fail(ErrorCodes.Overlap, "You have an overlapping booking for this time.");

        // 3. EXECUTE ATOMIC UPDATES
        using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            var creditUpdated = await _context.UserPackages
                .Where(p => p.Id == request.UserPackageId && p.RemainingCredits >= 1)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(p => p.RemainingCredits, p => p.RemainingCredits - 1)
                    .SetProperty(p => p.Version, p => p.Version + 1));

            if (creditUpdated == 0)
            {
                await transaction.RollbackAsync();
                return ServiceResult<int>.Fail(ErrorCodes.InsufficientCredits, "Insufficient credits.");
            }

            var seatTaken = await _context.TimetableSchedules
                .Where(s => s.Id == request.ScheduleId && s.BookedCount < s.Capacity)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.BookedCount, x => x.BookedCount + 1)
                    .SetProperty(x => x.Version, x => x.Version + 1));

            if (seatTaken == 0)
            {
                await transaction.RollbackAsync();
                return ServiceResult<int>.Fail(ErrorCodes.ScheduleFull, "Timetable schedule is full. Please join the waitlist.");
            }

            var booking = new Booking
            {
                UserId = request.UserId,
                ScheduleId = request.ScheduleId,
                UserPackageId = request.UserPackageId,
                Status = BookingStatus.Confirmed,
                BookedAt = now
            };
            _context.Bookings.Add(booking);
            await _context.SaveChangesAsync();

            _context.CreditTransactions.Add(new CreditTransaction
            {
                UserPackageId = request.UserPackageId,
                BookingId = booking.Id,
                Type = CreditTransactionType.Deduction,
                Amount = -1,
                CreatedAt = now
            });
            await _context.SaveChangesAsync();

            await transaction.CommitAsync();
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
        var booking = await _context.Bookings.Include(b => b.Schedule).FirstOrDefaultAsync(b => b.Id == request.BookingId && b.UserId == request.UserId);
        if (booking == null) return ServiceResult<bool>.Fail(ErrorCodes.NotFound, "Booking not found.");
        if (booking.Status != BookingStatus.Confirmed) return ServiceResult<bool>.Fail(ErrorCodes.ValidationError, "Only confirmed bookings can be cancelled.");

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
        if (schedule == null) return ServiceResult<int>.Fail(ErrorCodes.NotFound, "Schedule not found.");

        if (schedule.BookedCount < schedule.Capacity)
            return ServiceResult<int>.Fail(ErrorCodes.ValidationError, "Schedule is not full. You can book directly.");

        var alreadyInWaitlist = await _context.WaitlistEntries.AnyAsync(w => w.UserId == request.UserId && w.ScheduleId == request.ScheduleId && w.Status == WaitlistStatus.Waiting);
        if (alreadyInWaitlist) return ServiceResult<int>.Fail(ErrorCodes.ValidationError, "Already in waitlist.");

        var userPackage = await _context.UserPackages.FirstOrDefaultAsync(p => p.Id == request.UserPackageId && p.UserId == request.UserId);
        if (userPackage == null) return ServiceResult<int>.Fail(ErrorCodes.NotFound, "User package not found.");
        if (userPackage.ExpiresAt < DateTime.UtcNow) return ServiceResult<int>.Fail(ErrorCodes.PackageExpired, "Package has expired.");
        if (userPackage.RemainingCredits < 1) return ServiceResult<int>.Fail(ErrorCodes.InsufficientCredits, "Insufficient credits.");
        if (userPackage.BusinessId != schedule.BusinessId) return ServiceResult<int>.Fail(ErrorCodes.BusinessMismatch, "Package does not belong to the same business as the schedule.");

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
}