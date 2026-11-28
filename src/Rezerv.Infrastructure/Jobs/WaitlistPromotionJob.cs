using Microsoft.EntityFrameworkCore;
using Rezerv.Domain.Entities;
using Rezerv.Domain.Enums;
using Rezerv.Infrastructure.Persistence;

namespace Rezerv.Infrastructure.Jobs;

public class WaitlistPromotionJob
{
    private readonly RezervDbContext _context;

    public WaitlistPromotionJob(RezervDbContext context)
    {
        _context = context;
    }

    // This method will now be called on a schedule by Hangfire
    public async Task PromoteWaitlistedUsers()
    {
        // 1. Find ALL schedules that have available slots AND have people waiting
        var schedulesWithOpenings = await _context.TimetableSchedules
            .Where(s => s.BookedCount < s.Capacity &&
                        _context.WaitlistEntries.Any(w => w.ScheduleId == s.Id && w.Status == WaitlistStatus.Waiting))
            .ToListAsync();

        foreach (var schedule in schedulesWithOpenings)
        {
            // 2. Process the waitlist for this specific schedule
            await ProcessScheduleWaitlistAsync(schedule);
        }
    }

    public async Task CleanExpiredWaitlists()
    {
        var now = DateTime.UtcNow;

        // Find all waitlist entries that are still waiting, but the class has already ended
        var expiredEntries = await _context.WaitlistEntries
            .Include(w => w.Schedule)
            .Where(w => w.Status == WaitlistStatus.Waiting && w.Schedule.EndTime < now)
            .ToListAsync();

        if (!expiredEntries.Any()) return;

        foreach (var entry in expiredEntries)
        {
            entry.Status = WaitlistStatus.Expired;
            entry.ProcessedAt = now;
        }

        await _context.SaveChangesAsync();
    }

    private async Task ProcessScheduleWaitlistAsync(TimetableSchedule schedule)
    {
        // Get waiting users in FIFO order
        var waitlistUsers = await _context.WaitlistEntries
            .Where(w => w.ScheduleId == schedule.Id && w.Status == WaitlistStatus.Waiting)
            .OrderBy(w => w.CreatedAt)
            .ToListAsync();

        foreach (var nextInLine in waitlistUsers)
        {
            // Stop if the schedule becomes full
            if (schedule.BookedCount >= schedule.Capacity) break;

            // Check if they have a valid package at this exact moment
            var userPackage = await _context.UserPackages
                .Where(p => p.UserId == nextInLine.UserId
                         && p.BusinessId == schedule.BusinessId
                         && p.RemainingCredits > 0
                         && p.ExpiresAt > DateTime.UtcNow)
                .FirstOrDefaultAsync();

            if (userPackage == null)
            {
                // They don't have a package. Mark them as cancelled and move to next user.
                nextInLine.Status = WaitlistStatus.Cancelled;
                nextInLine.ProcessedAt = DateTime.UtcNow;
                continue;
            }

            // Promote them
            userPackage.RemainingCredits -= 1;
            schedule.BookedCount += 1;
            schedule.Version += 1;

            nextInLine.Status = WaitlistStatus.Promoted;
            nextInLine.ProcessedAt = DateTime.UtcNow;

            var booking = new Booking
            {
                UserId = nextInLine.UserId,
                ScheduleId = schedule.Id,
                UserPackageId = userPackage.Id,
                Status = BookingStatus.Confirmed,
                BookedAt = DateTime.UtcNow
            };
            _context.Bookings.Add(booking);
            await _context.SaveChangesAsync(); // Save to get Booking.Id

            _context.CreditTransactions.Add(new CreditTransaction
            {
                UserPackageId = userPackage.Id,
                BookingId = booking.Id,
                Type = CreditTransactionType.Deduction,
                Amount = -1,
                CreatedAt = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
        }

        // Save any status changes (e.g., if users were skipped/cancelled)
        await _context.SaveChangesAsync();
    }
}