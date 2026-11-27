namespace Rezerv.Application.Common.Models;

public class JoinWaitlistRequest
{
    public int UserId { get; set; }
    public int ScheduleId { get; set; }
    public int UserPackageId { get; set; }
}