namespace Rezerv.Application.Common.Models;

public static class ErrorCodes
{
    // Auth / General
    public const string NotFound = "NOT_FOUND";
    public const string Busy = "SYSTEM_BUSY";
    public const string ValidationError = "VALIDATION_ERROR";

    // Booking Specific
    public const string ClassStarted = "CLASS_STARTED";
    public const string AlreadyBooked = "ALREADY_BOOKED";
    public const string ScheduleFull = "SCHEDULE_FULL";
    public const string BusinessMismatch = "BUSINESS_MISMATCH";
    public const string PackageExpired = "PACKAGE_EXPIRED";
    public const string InsufficientCredits = "INSUFFICIENT_CREDITS";
    public const string Overlap = "SCHEDULE_OVERLAP";
}
