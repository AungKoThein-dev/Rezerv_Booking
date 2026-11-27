using Rezerv.Application.Common.Interfaces;
using StackExchange.Redis;

namespace Rezerv.Infrastructure.Services;

public class RedisDistributedLockService : IDistributedLockService
{
    private readonly IConnectionMultiplexer _redis;

    public RedisDistributedLockService(IConnectionMultiplexer redis)
    {
        _redis = redis;
    }

    public async Task<IDisposable?> AcquireLockAsync(string resource, TimeSpan expiry, TimeSpan waitTime)
    {
        var db = _redis.GetDatabase();
        var lockKey = $"lock:{resource}";
        // A unique token for this specific lock request
        var lockValue = Guid.NewGuid().ToString();
        var startTime = DateTime.UtcNow;

        while (DateTime.UtcNow - startTime < waitTime)
        {
            // SET key value NX PX timeout (Atomic operation)
            var acquired = await db.StringSetAsync(
                lockKey,
                lockValue,
                expiry: expiry,
                when: When.NotExists);

            if (acquired)
            {
                return new RedisLockHandle(db, lockKey, lockValue);
            }

            // Wait 100ms before trying again
            await Task.Delay(100);
        }

        return null; // Timed out waiting for lock
    }

    private class RedisLockHandle : IDisposable
    {
        private readonly IDatabase _db;
        private readonly string _lockKey;
        private readonly string _lockValue;
        private bool _disposed;

        public RedisLockHandle(IDatabase db, string lockKey, string lockValue)
        {
            _db = db;
            _lockKey = lockKey;
            _lockValue = lockValue;
        }

        public void Dispose()
        {
            if (_disposed) return;

            // Only delete the lock if we are the owner (using a Lua script for safety)
            var script = @"
                if redis.call('get', KEYS[1]) == ARGV[1] then
                    return redis.call('del', KEYS[1])
                else
                    return 0
                end";

            _db.ScriptEvaluate(script, new RedisKey[] { _lockKey }, new RedisValue[] { _lockValue });
            _disposed = true;
        }
    }
}