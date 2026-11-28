using Microsoft.AspNetCore.Mvc;
using Rezerv.Application.Common.Models;
using Rezerv.Application.Services;

namespace Rezerv.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class WaitlistController : BaseApiController
{
    private readonly IBookingService _bookingService;

    public WaitlistController(IBookingService bookingService)
    {
        _bookingService = bookingService;
    }

    [HttpPost]
    public async Task<IActionResult> JoinWaitlist([FromBody] JoinWaitlistRequest request)
    {
        var result = await _bookingService.JoinWaitlistAsync(request);
        return HandleResult(result);
    }
}