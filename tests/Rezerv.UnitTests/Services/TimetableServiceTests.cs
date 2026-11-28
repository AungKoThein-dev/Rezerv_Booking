using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Moq;
using Rezerv.Application.Common.Models;
using Rezerv.Domain.Entities;
using Rezerv.Infrastructure.Persistence;
using Rezerv.Infrastructure.Services.Implementations;
using StackExchange.Redis;

namespace Rezerv.UnitTests.Services;

public class TimetableServiceTests
{
    private readonly RezervDbContext _context;
    private readonly Mock<IConnectionMultiplexer> _mockRedis;
    private readonly Mock<IDatabase> _mockDatabase;
    private readonly TimetableService _timetableService;

    public TimetableServiceTests()
    {
        var options = new DbContextOptionsBuilder<RezervDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        _context = new RezervDbContext(options);

        _mockDatabase = new Mock<IDatabase>();
        _mockRedis = new Mock<IConnectionMultiplexer>();
        _mockRedis.Setup(x => x.GetDatabase(It.IsAny<int>(), It.IsAny<object>()))
                  .Returns(_mockDatabase.Object);

        _timetableService = new TimetableService(_context, _mockRedis.Object);
    }

    [Fact]
    public async Task GetTimetableAsync_ShouldReturnFromDatabase_AndSaveToCache_WhenCacheIsEmpty()
    {
        // ARRANGE
        var business = new Business { Id = 1, Name = "Test Business" };
        var schedule = new TimetableSchedule
        {
            Id = 1,
            BusinessId = 1,
            ClassName = "Yoga",
            StartTime = DateTime.UtcNow.AddDays(1),
            EndTime = DateTime.UtcNow.AddDays(1).AddHours(1),
            Capacity = 10,
            BookedCount = 5
        };
        _context.Businesses.Add(business);
        _context.TimetableSchedules.Add(schedule);
        await _context.SaveChangesAsync();

        // Mock Redis to return NULL (Cache Miss)
        _mockDatabase.Setup(db => db.StringGetAsync(It.IsAny<RedisKey>(), It.IsAny<CommandFlags>()))
                     .ReturnsAsync(RedisValue.Null);

        // ACT
        var result = await _timetableService.GetTimetableAsync(null, null);

        // ASSERT
        Assert.Single(result);
        Assert.Equal("Yoga", result[0].ClassName);

        // Verify it saved to Redis
        _mockDatabase.Verify(db => db.StringSetAsync(
            It.IsAny<RedisKey>(),
            It.IsAny<RedisValue>(),
            It.IsAny<Expiration>(),
            It.IsAny<ValueCondition>(),
            It.IsAny<CommandFlags>()), Times.Once);
            }

    [Fact]
    public async Task GetTimetableAsync_ShouldReturnFromCache_WhenCacheIsNotEmpty()
    {
        // ARRANGE
        var cachedSchedules = new List<TimetableDto>
        {
            new TimetableDto { ScheduleId = 99, ClassName = "Cached Yoga", BusinessName = "Cached Biz" }
        };
        var serializedData = JsonSerializer.Serialize(cachedSchedules);

        // Mock Redis to return the serialized data (Cache Hit)
        _mockDatabase.Setup(db => db.StringGetAsync(It.IsAny<RedisKey>(), It.IsAny<CommandFlags>()))
                     .ReturnsAsync(serializedData);

        // ACT
        var result = await _timetableService.GetTimetableAsync(null, null);

        // ASSERT
        Assert.Single(result);
        Assert.Equal(99, result[0].ScheduleId);
        Assert.Equal("Cached Yoga", result[0].ClassName);

        // Verify it did NOT save to Redis again (because it was already there)
        _mockDatabase.Verify(db => db.StringSetAsync(
            It.IsAny<RedisKey>(),
            It.IsAny<RedisValue>(),
            It.IsAny<TimeSpan?>(),
            It.IsAny<When>(),
            It.IsAny<CommandFlags>()), Times.Never);
    }
}