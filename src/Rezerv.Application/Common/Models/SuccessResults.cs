namespace Rezerv.Application.Common.Models;

public static class SuccessCodes
{
    public const string BookingConfirmed = "BOOKING_CONFIRMED";
    public const string BookingCancelledWithRefund = "BOOKING_CANCELLED_WITH_REFUND";
    public const string BookingCancelledNoRefund = "BOOKING_CANCELLED_NO_REFUND";
    public const string PackagePurchased = "PACKAGE_PURCHASED";

    public const string WaitlistJoined = "WAITLIST_JOINED";
}

public class BookClassResponse
{
    public int BookingId { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}

public class CancelBookingResponse
{
    public int BookingId { get; set; }
    public bool Refunded { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}

public class PurchasePackageResponse
{
    public int UserPackageId { get; set; }
    public int Credits { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}

public class JoinWaitlistResponse
{
    public int WaitlistId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}