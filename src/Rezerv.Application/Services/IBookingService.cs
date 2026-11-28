using Rezerv.Application.Common.Models;

namespace Rezerv.Application.Services;

public interface IBookingService
{
    Task<ServiceResult<BookClassResponse>> BookClassAsync(BookClassRequest request);
    Task<ServiceResult<CancelBookingResponse>> CancelBookingAsync(CancelBookingRequest request);
    Task<ServiceResult<JoinWaitlistResponse>> JoinWaitlistAsync(JoinWaitlistRequest request);
}