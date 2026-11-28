using Microsoft.EntityFrameworkCore;
using Rezerv.Application.Common.Models;
using Rezerv.Application.Services.Interfaces;
using Rezerv.Domain.Entities;
using Rezerv.Infrastructure.Persistence;

namespace Rezerv.Infrastructure.Services.Implementations;

public class PackageService : IPackageService
{
    private readonly RezervDbContext _context;

    public PackageService(RezervDbContext context)
    {
        _context = context;
    }

    public async Task<List<PackageDto>> GetAvailablePackagesAsync()
    {
        return await _context.PackageDefinitions
            .Include(p => p.Business)
            .Select(p => new PackageDto
            {
                Id = p.Id,
                BusinessId = p.BusinessId,
                BusinessName = p.Business.Name,
                Name = p.Name,
                Credits = p.Credits,
                ValidityDays = p.ValidityDays,
                Price = p.Price
            })
            .ToListAsync();
    }

    public async Task<ServiceResult<PurchasePackageResponse>> PurchasePackageAsync(PurchasePackageRequest request)
    {
        var userExists = await _context.Users.AnyAsync(u => u.Id == request.UserId);
        if (!userExists) return ServiceResult<PurchasePackageResponse>.Fail(ErrorCodes.NotFound, BookingMessage.UserNotFound);

        var packageDef = await _context.PackageDefinitions.FirstOrDefaultAsync(p => p.Id == request.PackageDefinitionId);
        if (packageDef == null) return ServiceResult<PurchasePackageResponse>.Fail(ErrorCodes.NotFound, BookingMessage.UserPackageNotFound);

        var userPackage = new UserPackage
        {
            UserId = request.UserId,
            BusinessId = packageDef.BusinessId,
            PackageDefinitionId = packageDef.Id,
            TotalCredits = packageDef.Credits,
            RemainingCredits = packageDef.Credits,
            ExpiresAt = DateTime.UtcNow.AddDays(packageDef.ValidityDays),
            Version = 1
        };

        _context.UserPackages.Add(userPackage);
        await _context.SaveChangesAsync();

        return ServiceResult<PurchasePackageResponse>
            .Ok(new PurchasePackageResponse 
            { 
                UserPackageId = userPackage.Id,
                Code = SuccessCodes.PackagePurchased,
                Message = BookingMessage.PackagePurchased,
                Credits = userPackage.TotalCredits,
            });
    }
}