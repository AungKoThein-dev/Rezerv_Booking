using Microsoft.AspNetCore.Mvc;
using Rezerv.Application.Common.Models;

namespace Rezerv.Api.Controllers;

[ApiController]
public abstract class BaseApiController : ControllerBase
{
    protected IActionResult HandleResult<T>(ServiceResult<T> result)
    {
        if (result.IsSuccess)
        {
            // 200 OK or 201 Created depending on context. 
            // For simplicity, we use 200 OK here. You can change to 201 for POSTs.
            return Ok(result.Data);
        }

        var statusCode = result.ErrorCode switch
        {
            ErrorCodes.NotFound => StatusCodes.Status404NotFound,
            ErrorCodes.ScheduleFull or ErrorCodes.AlreadyBooked or ErrorCodes.Overlap => StatusCodes.Status409Conflict,
            ErrorCodes.Busy => StatusCodes.Status429TooManyRequests,
            _ => StatusCodes.Status422UnprocessableEntity
        };

        return Problem(
            title: result.ErrorCode,
            detail: result.Message,
            statusCode: statusCode,
            extensions: new Dictionary<string, object?> { ["code"] = result.ErrorCode }
        );
    }
}