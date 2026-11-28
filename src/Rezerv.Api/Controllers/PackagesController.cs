using Microsoft.AspNetCore.Mvc;
using Rezerv.Application.Common.Models;
using Rezerv.Application.Services.Interfaces;

namespace Rezerv.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PackagesController : BaseApiController
{
    private readonly IPackageService _packageService;

    public PackagesController(IPackageService packageService)
    {
        _packageService = packageService;
    }

    [HttpGet]
    public async Task<IActionResult> GetPackages()
    {
        var packages = await _packageService.GetAvailablePackagesAsync();
        return Ok(packages);
    }

    [HttpPost("purchase")]
    public async Task<IActionResult> PurchasePackage([FromBody] PurchasePackageRequest request)
    {
        var result = await _packageService.PurchasePackageAsync(request);
        return HandleResult(result);
    }
}