using Rezerv.Application.Common.Models;

namespace Rezerv.Application.Services.Interfaces;

public interface IPackageService
{
    Task<List<PackageDto>> GetAvailablePackagesAsync();
    Task<ServiceResult<int>> PurchasePackageAsync(PurchasePackageRequest request);
}