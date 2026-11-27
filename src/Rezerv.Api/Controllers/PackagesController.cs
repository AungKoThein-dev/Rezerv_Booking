using Microsoft.AspNetCore.Mvc;
using Rezerv.Application.Common.Models;
using Rezerv.Application.Services.Interfaces;

namespace Rezerv.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PackagesController : ControllerBase
{
    private readonly IPackageService _packageService;

    public PackagesController(IPackageService packageService)
    {
        _packageService = packageService;
    }

    /// <summary>
    /// Get all available package definitions.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetPackages()
    {
        var packages = await _packageService.GetAvailablePackagesAsync();
        return Ok(packages);
    }

    /// <summary>
    /// Purchase a package (Mock payment).
    /// </summary>
    [HttpPost("purchase")]
    public async Task<IActionResult> PurchasePackage([FromBody] PurchasePackageRequest request)
    {
        var result = await _packageService.PurchasePackageAsync(request);

        if (!result.IsSuccess)
            return BadRequest(new { message = result.ErrorMessage });

        return Ok(new { message = "Package purchased successfully", userPackageId = result.Data });
    }
}