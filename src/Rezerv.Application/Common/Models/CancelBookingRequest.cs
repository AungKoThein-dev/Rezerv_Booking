namespace Rezerv.Application.Common.Models;

public class CancelBookingRequest
{
    public int UserId { get; set; }
    public int BookingId { get; set; }
}