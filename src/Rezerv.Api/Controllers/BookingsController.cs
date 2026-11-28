using Microsoft.AspNetCore.Mvc;
using Rezerv.Application.Common.Models;
using Rezerv.Application.Services;

namespace Rezerv.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class BookingsController : BaseApiController
{
    private readonly IBookingService _bookingService;

    public BookingsController(IBookingService bookingService)
    {
        _bookingService = bookingService;
    }

    [HttpPost]
    public async Task<IActionResult> BookClass([FromBody] BookClassRequest request)
    {
        var result = await _bookingService.BookClassAsync(request);
        return HandleResult(result);
    }

    [HttpPost("cancel")]
    public async Task<IActionResult> CancelBooking([FromBody] CancelBookingRequest request)
    {
        var result = await _bookingService.CancelBookingAsync(request);
        return HandleResult(result);
    }
}