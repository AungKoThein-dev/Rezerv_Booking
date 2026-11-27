using Rezerv.Application.Common.Models;

namespace Rezerv.Application.Services.Interfaces;

public interface IBookingService
{
    Task<ServiceResult<int>> BookClassAsync(BookClassRequest request);
    Task<ServiceResult<bool>> CancelBookingAsync(CancelBookingRequest request);
    Task<ServiceResult<int>> JoinWaitlistAsync(JoinWaitlistRequest request);
}