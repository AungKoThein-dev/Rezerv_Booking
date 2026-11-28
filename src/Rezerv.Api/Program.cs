using Hangfire;
using Hangfire.MySql;
using Microsoft.EntityFrameworkCore;
using Rezerv.Application.Common.Interfaces;
using Rezerv.Application.Services;
using Rezerv.Application.Services.Interfaces;
using Rezerv.Infrastructure.Jobs;
using Rezerv.Infrastructure.Persistence;
using Rezerv.Infrastructure.Persistence.Seed;
using Rezerv.Infrastructure.Services;
using Rezerv.Infrastructure.Services.Implementations;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

// Add db service
builder.Services.AddDbContext<RezervDbContext>(options =>
{
    var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
    options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString));
});

var redisConnection = builder.Configuration.GetConnectionString("Redis");
builder.Services.AddSingleton<IConnectionMultiplexer>(
    ConnectionMultiplexer.Connect(redisConnection!));

// Add Hangfire Services
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddHangfire(configuration => configuration
    .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
    .UseSimpleAssemblyNameTypeSerializer()
    .UseRecommendedSerializerSettings()
    .UseStorage(new MySqlStorage(connectionString, new MySqlStorageOptions
    {
        TablesPrefix = "Hangfire" // Prefix so it doesn't clash with your tables
    }))
);

// Add Hangfire Server (to actually process the jobs)
builder.Services.AddHangfireServer();

// Add services
builder.Services.AddScoped<WaitlistPromotionJob>();
builder.Services.AddScoped<IDistributedLockService, RedisDistributedLockService>();
builder.Services.AddScoped<IPackageService, PackageService>();
builder.Services.AddScoped<ITimetableService, TimetableService>();
builder.Services.AddScoped<IBookingService, BookingService>();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var recurringJobManager = scope.ServiceProvider.GetRequiredService<IRecurringJobManager>();

    // "waitlist-promoter" is a unique ID for this job.
    // "*/1 * * * *" means it runs every 1 minute (standard CRON expression).
    recurringJobManager.AddOrUpdate<WaitlistPromotionJob>(
        "waitlist-promoter",
        job => job.PromoteWaitlistedUsers(),
        "*/1 * * * *"
    );

    // Clean up expired waitlists every day at midnight
    recurringJobManager.AddOrUpdate<WaitlistPromotionJob>(
        "waitlist-cleanup",
        job => job.CleanExpiredWaitlists(),
        Cron.Daily()
    );
}

// 1. CONFIGURE SEEDING HERE
if (app.Environment.IsDevelopment())
{
    using (var scope = app.Services.CreateScope())
    {
        var services = scope.ServiceProvider;
        try
        {
            var context = services.GetRequiredService<RezervDbContext>();
            //context.Database.Migrate(); // Run this if you want auto-migrations
            await ApplicationDbContextSeed.SeedAsync(context);
        }
        catch (Exception ex)
        {
            var logger = services.GetRequiredService<ILogger<Program>>();
            logger.LogError(ex, "An error occurred while seeding the database.");
        }
    }
}

// CONFIGURE HTTP PIPELINE
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();

    // Hangfire Dashboard at /hangfire
    app.UseHangfireDashboard("/hangfire", new DashboardOptions
    {
        Authorization = new[] { new Hangfire.Dashboard.LocalRequestsOnlyAuthorizationFilter() }
    });
}

app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

app.Run();