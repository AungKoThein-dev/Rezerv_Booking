using Microsoft.AspNetCore.Mvc;
using Rezerv.Application.Services.Interfaces;

namespace Rezerv.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TimetableController : ControllerBase
{
    private readonly ITimetableService _timetableService;

    public TimetableController(ITimetableService timetableService)
    {
        _timetableService = timetableService;
    }

    /// <summary>
    /// Get timetable schedules with optional filtering by business and date.
    /// </summary>
    /// <param name="businessId">Optional: Filter by Business ID</param>
    /// <param name="date">Optional: Filter by Date (yyyy-MM-dd)</param>
    [HttpGet]
    public async Task<IActionResult> GetTimetable([FromQuery] int? businessId, [FromQuery] DateTime? date)
    {
        var schedules = await _timetableService.GetTimetableAsync(businessId, date);
        return Ok(schedules);
    }
}