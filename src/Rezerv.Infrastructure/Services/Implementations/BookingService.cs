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

    public async Task<ServiceResult<BookClassResponse>> BookClassAsync(BookClassRequest request)
    {
        // 1. DOUBLE LOCK
        var userLockResource = $"lock:user:{request.UserId}";
        using var userLock = await _lockService.AcquireLockAsync(userLockResource, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(5));

        if (userLock == null)
            return ServiceResult<BookClassResponse>
                .Fail(ErrorCodes.Busy, BookingMessage.BookingBusy);

        var scheduleLockResource = $"lock:schedule:{request.ScheduleId}";
        using var scheduleLock = await _lockService.AcquireLockAsync(scheduleLockResource, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(5));

        if (scheduleLock == null)
            return ServiceResult<BookClassResponse>.
                Fail(ErrorCodes.Busy, BookingMessage.BookingSystemBusy);

        var now = DateTime.UtcNow;

        // 2. FETCH AND VALIDATE
        var schedule = await _context.TimetableSchedules.FirstOrDefaultAsync(s => s.Id == request.ScheduleId);
        if (schedule == null) 
            return ServiceResult<BookClassResponse>
                .Fail(ErrorCodes.NotFound, BookingMessage.ScheduleNotFound);

        var userPackage = await _context.UserPackages.FirstOrDefaultAsync(p => p.Id == request.UserPackageId && p.UserId == request.UserId);
        if (userPackage == null) 
            return ServiceResult<BookClassResponse>
                .Fail(ErrorCodes.NotFound, BookingMessage.UserPackageNotFound);

        if (now >= schedule.StartTime)
            return ServiceResult<BookClassResponse>
                .Fail(ErrorCodes.ClassStarted, BookingMessage.ClassStarted);

        var alreadyBooked = await _context.Bookings.AnyAsync(b => b.UserId == request.UserId && b.ScheduleId == request.ScheduleId && b.Status == BookingStatus.Confirmed);
        if (alreadyBooked)
            return ServiceResult<BookClassResponse>
                .Fail(ErrorCodes.AlreadyBooked, BookingMessage.AlreadyBooked);

        if (schedule.BookedCount >= schedule.Capacity)
            return ServiceResult<BookClassResponse>
                .Fail(ErrorCodes.ScheduleFull, BookingMessage.ScheduleFull);

        if (userPackage.BusinessId != schedule.BusinessId)
            return ServiceResult<BookClassResponse>
                .Fail(ErrorCodes.BusinessMismatch, BookingMessage.BusinessMismatch);

        if (userPackage.ExpiresAt < now)
            return ServiceResult<BookClassResponse>
                .Fail(ErrorCodes.PackageExpired, BookingMessage.PackageExpired);

        if (userPackage.RemainingCredits < 1)
            return ServiceResult<BookClassResponse>
                .Fail(ErrorCodes.InsufficientCredits, BookingMessage.InsufficientCredits);

        // Overlap
        var hasOverlap = await _context.Bookings
            .Include(b => b.Schedule)
            .AnyAsync(b => b.UserId == request.UserId
                && b.Status == BookingStatus.Confirmed
                && b.Schedule.StartTime < schedule.EndTime
                && b.Schedule.EndTime > schedule.StartTime);

        if (hasOverlap) return ServiceResult<BookClassResponse>
                .Fail(ErrorCodes.Overlap, "You have an overlapping booking for this time.");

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
                return ServiceResult<BookClassResponse>.Fail(ErrorCodes.InsufficientCredits, "Insufficient credits.");
            }

            var seatTaken = await _context.TimetableSchedules
                .Where(s => s.Id == request.ScheduleId && s.BookedCount < s.Capacity)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.BookedCount, x => x.BookedCount + 1)
                    .SetProperty(x => x.Version, x => x.Version + 1));

            if (seatTaken == 0)
            {
                await transaction.RollbackAsync();
                return ServiceResult<BookClassResponse>.Fail(ErrorCodes.ScheduleFull, "Timetable schedule is full. Please join the waitlist.");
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

            return ServiceResult<BookClassResponse>.Ok(new BookClassResponse
            {
                BookingId = booking.Id,
                Status = "Confirmed",
                Code = SuccessCodes.BookingConfirmed,
                Message = BookingMessage.BookingCreated
            });
        }
        catch (Exception)
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<ServiceResult<CancelBookingResponse>> CancelBookingAsync(CancelBookingRequest request)
    {
        var booking = await _context.Bookings.Include(b => b.Schedule).FirstOrDefaultAsync(b => b.Id == request.BookingId && b.UserId == request.UserId);
        if (booking == null) return ServiceResult<CancelBookingResponse>.Fail(ErrorCodes.NotFound, BookingMessage.BookingNotFound);
        if (booking.Status != BookingStatus.Confirmed) return ServiceResult<CancelBookingResponse>.Fail(ErrorCodes.ValidationError, BookingMessage.OnlyConfirmedBookingsCanBeCancelled);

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

            return ServiceResult<CancelBookingResponse>.Ok(new CancelBookingResponse
            {
                BookingId = booking.Id,
                Refunded = isEligibleForRefund,
                Code = isEligibleForRefund ? SuccessCodes.BookingCancelledWithRefund : SuccessCodes.BookingCancelledNoRefund,
                Message = isEligibleForRefund ? BookingMessage.BookingCancelledWithRefund : BookingMessage.BookingCancelledNoRefund
            });
        }
        catch (Exception)
        {
            await transaction.RollbackAsync();
            throw;
        }
    }


    public async Task<ServiceResult<JoinWaitlistResponse>> JoinWaitlistAsync(JoinWaitlistRequest request)
    {
        var schedule = await _context.TimetableSchedules.FindAsync(request.ScheduleId);
        if (schedule == null) return ServiceResult<JoinWaitlistResponse>.Fail(ErrorCodes.NotFound, BookingMessage.ScheduleNotFound);

        if (schedule.BookedCount < schedule.Capacity)
            return ServiceResult<JoinWaitlistResponse>.Fail(ErrorCodes.ValidationError, BookingMessage.ScheduleFull);

        var alreadyInWaitlist = await _context.WaitlistEntries.AnyAsync(w => w.UserId == request.UserId && w.ScheduleId == request.ScheduleId && w.Status == WaitlistStatus.Waiting);
        if (alreadyInWaitlist) return ServiceResult<JoinWaitlistResponse>.Fail(ErrorCodes.ValidationError, BookingMessage.AlreadyInWaitlist);

        var userPackage = await _context.UserPackages.FirstOrDefaultAsync(p => p.Id == request.UserPackageId && p.UserId == request.UserId);
        if (userPackage == null) return ServiceResult<JoinWaitlistResponse>.Fail(ErrorCodes.NotFound, BookingMessage.UserPackageNotFound);
        if (userPackage.ExpiresAt < DateTime.UtcNow) return ServiceResult<JoinWaitlistResponse>.Fail(ErrorCodes.PackageExpired, BookingMessage.PackageExpired);
        if (userPackage.RemainingCredits < 1) return ServiceResult<JoinWaitlistResponse>.Fail(ErrorCodes.InsufficientCredits, BookingMessage.InsufficientCredits);
        if (userPackage.BusinessId != schedule.BusinessId) return ServiceResult<JoinWaitlistResponse>.Fail(ErrorCodes.BusinessMismatch, BookingMessage.BusinessMismatch);

        var entry = new WaitlistEntry
        {
            UserId = request.UserId,
            ScheduleId = request.ScheduleId,
            Status = WaitlistStatus.Waiting,
            CreatedAt = DateTime.UtcNow
        };
        _context.WaitlistEntries.Add(entry);
        await _context.SaveChangesAsync();

        return ServiceResult<JoinWaitlistResponse>.Ok(new JoinWaitlistResponse
        {
            WaitlistId = entry.Id,
            Code = SuccessCodes.WaitlistJoined,
            Message = BookingMessage.WaitlistJoined
        });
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