using Microsoft.AspNetCore.Mvc;
using Rezerv.Application.Common.Models;
using Rezerv.Application.Services.Interfaces;

namespace Rezerv.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class WaitlistController : ControllerBase
{
    private readonly IBookingService _bookingService;

    public WaitlistController(IBookingService bookingService)
    {
        _bookingService = bookingService;
    }

    /// <summary>
    /// Join the waitlist for a full timetable schedule.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> JoinWaitlist([FromBody] JoinWaitlistRequest request)
    {
        var result = await _bookingService.JoinWaitlistAsync(request);

        if (!result.IsSuccess)
            return BadRequest(new { message = result.ErrorMessage });

        return Ok(new { message = "Joined waitlist successfully", waitlistEntryId = result.Data });
    }
}