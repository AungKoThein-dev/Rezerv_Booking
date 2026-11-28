using System;
using System.Collections.Generic;
using System.Text;

namespace Rezerv.Application.Common.Models
{
    public class BookingMessage
    {
        public const string BookingCreated = "Booking created successfully.";
        public const string BookingBusy = "You have another request in progress.";
        public const string BookingSystemBusy = "System is busy processing other bookings for this class.";
        public const string ScheduleNotFound = "Timetable schedule not found.";
        public const string UserPackageNotFound = "User package not found.";

        public const string ClassStarted = "This class has already started.";
        public const string AlreadyBooked = "You already have a booking for this class.";
        public const string ScheduleFull = "Timetable schedule is full. Please join the waitlist.";
        public const string BusinessMismatch = "Package does not belong to the same business as the schedule.";
        public const string PackageExpired = "Package has expired.";
        public const string InsufficientCredits = "Insufficient credits.";
        public const string Overlap = "You have an overlapping booking for this time.";
        public const string BookingNotFound = "Booking not found.";
        public const string OnlyConfirmedBookingsCanBeCancelled = "Only confirmed bookings can be cancelled.";
        public const string BookingCancelledWithRefund = "Booking cancelled successfully. Refund has been issued.";
        public const string BookingCancelledNoRefund = "Booking cancelled successfully. No refund issued.";
        public const string AlreadyInWaitlist = "You are already in the waitlist for this class.";
        public const string WaitlistJoined = "You have successfully joined the waitlist for this class.";
        public const string UserNotFound = "User not found.";
        public const string PackagePurchased = "Package purchased successfully.";

    }
}
