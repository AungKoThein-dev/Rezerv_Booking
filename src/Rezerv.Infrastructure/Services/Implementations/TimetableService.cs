using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Rezerv.Application.Common.Models;
using Rezerv.Application.Services.Interfaces;
using Rezerv.Infrastructure.Persistence;
using StackExchange.Redis;

namespace Rezerv.Infrastructure.Services.Implementations;

public class TimetableService : ITimetableService
{
    private readonly RezervDbContext _context;
    private readonly IConnectionMultiplexer _redis;

    public TimetableService(RezervDbContext context, IConnectionMultiplexer redis)
    {
        _context = context;
        _redis = redis;
    }

    public async Task<List<TimetableDto>> GetTimetableAsync(int? businessId, DateTime? date)
    {
        var cacheKey = $"timetable:{businessId ?? 0}:{date?.ToString("yyyy-MM-dd") ?? "all"}";
        var db = _redis.GetDatabase();

        // 1. Try to get from Redis Cache
        var cachedData = await db.StringGetAsync(cacheKey);
        if (cachedData.HasValue)
        {
            return JsonSerializer.Deserialize<List<TimetableDto>>(cachedData.ToString()) ?? new List<TimetableDto>();
        }

        // 2. Cache Miss - Query Database
        var query = _context.TimetableSchedules
            .Include(t => t.Business)
            .AsQueryable();

        if (businessId.HasValue)
        {
            query = query.Where(t => t.BusinessId == businessId.Value);
        }

        if (date.HasValue)
        {
            query = query.Where(t => t.StartTime.Date == date.Value.Date);
        }

        var schedules = await query
            .Select(t => new TimetableDto
            {
                ScheduleId = t.Id,
                ClassName = t.ClassName,
                InstructorName = t.InstructorName,
                StartTime = t.StartTime,
                EndTime = t.EndTime,
                AttendanceCount = t.BookedCount,
                AvailableSlots = t.Capacity - t.BookedCount, // Calculate remaining slots
                BusinessName = t.Business.Name
            })
            .ToListAsync();

        // 3. Save to Redis Cache (Expire in 5 minutes)
        var serializedData = JsonSerializer.Serialize(schedules);
        await db.StringSetAsync(cacheKey, serializedData, TimeSpan.FromMinutes(5));

        return schedules;
    }
}