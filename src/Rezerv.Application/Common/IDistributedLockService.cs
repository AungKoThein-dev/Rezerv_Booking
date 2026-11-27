namespace Rezerv.Application.Common.Interfaces;

public interface IDistributedLockService
{
    Task<IDisposable?> AcquireLockAsync(string resource, TimeSpan expiry, TimeSpan waitTime);
}