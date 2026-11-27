using Microsoft.AspNetCore.Mvc;
using Rezerv.Application.Common.Models;
using Rezerv.Application.Services.Interfaces;

namespace Rezerv.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class BookingsController : ControllerBase
{
    private readonly IBookingService _bookingService;

    public BookingsController(IBookingService bookingService)
    {
        _bookingService = bookingService;
    }

    /// <summary>
    /// Book a timetable schedule. Deducts 1 credit immediately.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> BookClass([FromBody] BookClassRequest request)
    {
        var result = await _bookingService.BookClassAsync(request);

        if (!result.IsSuccess)
            return BadRequest(new { message = result.ErrorMessage });

        return Ok(new { message = "Booking successful", bookingId = result.Data });
    }

    /// <summary>
    /// Cancel a booking. Refund applies if cancelled > 4 hours before start time.
    /// </summary>
    [HttpPost("cancel")]
    public async Task<IActionResult> CancelBooking([FromBody] CancelBookingRequest request)
    {
        var result = await _bookingService.CancelBookingAsync(request);

        if (!result.IsSuccess)
            return BadRequest(new { message = result.ErrorMessage });

        return Ok(new { message = "Booking cancelled", refunded = result.Data });
    }
}