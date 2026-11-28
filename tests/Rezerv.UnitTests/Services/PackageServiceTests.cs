using Microsoft.EntityFrameworkCore;
using Rezerv.Application.Common.Models;
using Rezerv.Domain.Entities;
using Rezerv.Infrastructure.Persistence;
using Rezerv.Infrastructure.Services.Implementations;

namespace Rezerv.UnitTests.Services;

public class PackageServiceTests
{
    private readonly RezervDbContext _context;
    private readonly PackageService _packageService;

    public PackageServiceTests()
    {
        var options = new DbContextOptionsBuilder<RezervDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;
        _context = new RezervDbContext(options);
        _packageService = new PackageService(_context);
    }

    [Fact]
    public async Task PurchasePackageAsync_ShouldCreateUserPackage_WithCorrectCreditsAndExpiry()
    {
        // ARRANGE
        var business = new Business { Id = 1, Name = "Test Business" };
        var packageDef = new PackageDefinition
        {
            Id = 1,
            BusinessId = 1,
            Name = "10 Class Pass",
            Credits = 10,
            ValidityDays = 30,
            Price = 100
        };
        var user = new User { Id = 1, Name = "Test User" };

        _context.Businesses.Add(business);
        _context.PackageDefinitions.Add(packageDef);
        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        var request = new PurchasePackageRequest { UserId = 1, PackageDefinitionId = 1 };

        // ACT
        var result = await _packageService.PurchasePackageAsync(request);

        // ASSERT
        Assert.True(result.IsSuccess);

        // Verify the UserPackage was created in the database
        var userPackage = await _context.UserPackages.FirstOrDefaultAsync();
        Assert.NotNull(userPackage);
        Assert.Equal(10, userPackage.TotalCredits);
        Assert.Equal(10, userPackage.RemainingCredits);
        Assert.Equal(1, userPackage.BusinessId);

        // Verify the expiry date is roughly 30 days from now
        var expectedExpiry = DateTime.UtcNow.AddDays(30);
        Assert.True((expectedExpiry - userPackage.ExpiresAt).TotalMinutes < 5); // Allow a 5-minute margin of error for test execution time
    }

    [Fact]
    public async Task PurchasePackageAsync_ShouldFail_WhenUserDoesNotExist()
    {
        // ARRANGE
        var request = new PurchasePackageRequest { UserId = 999, PackageDefinitionId = 1 };

        // ACT
        var result = await _packageService.PurchasePackageAsync(request);

        // ASSERT
        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.NotFound, result.ErrorCode);
    }
}