## Setup Instructions
1. Clone the repository.
2. Ensure Docker is running (for MySQL and Redis).
3. Run `docker-compose up -d` (if you created a compose file) or ensure local MySQL/Redis instances are running.
4. Update the connection strings in `appsettings.json` if necessary.
5. Run `dotnet ef database update` in the `Rezerv.Infrastructure` directory.
6. Run the API: `dotnet run --project Rezerv.Api`.
7. Navigate to `https://localhost:{port}/swagger` to test the endpoints.

## Architecture
This solution follows **Clean Architecture** principles:
- **Rezerv.Domain:** Contains core entities (Booking, UserPackage) and Enums. No external dependencies.
- **Rezerv.Application:** Contains DTOs, Interfaces, and Service definitions (business rules).
- **Rezerv.Infrastructure:** Contains EF Core DbContext, database migrations, Redis implementations, and Service implementations.
- **Rezerv.Api:** The presentation layer exposing REST endpoints via Controllers.

## Concurrency Strategy (Redis Distributed Lock)
To prevent overbooking when multiple users book simultaneously, I used a **Redis Distributed Lock** (`SET NX`). 
- When a user attempts to book a specific schedule, a lock is acquired for `lock:schedule:{id}`.
- The lock has a TTL (Time-To-Live) of 10 seconds to prevent deadlocks.
- If another user tries to book the same schedule, they wait up to 5 seconds before failing gracefully.
- Once the booking is complete, the lock is released using a Lua script to ensure the lock owner is the only one who can delete it.
- **Tradeoff:** This serializes bookings for a *single* schedule. Users booking *different* schedules are not blocked by each other.

## Caching Strategy (Redis)
- The `GET /api/timetable` endpoint uses the **Cache-Aside Pattern**.
- The response is cached in Redis for 5 minutes.
- When a booking is made or cancelled, the cache for that business and date is invalidated (deleted) to ensure data consistency.
- **Tradeoff:** Reduces database load significantly for read-heavy endpoints, but introduces a 5-minute staleness window if the cache is not explicitly invalidated.

## Assumptions Made
1. **Waitlist Promotion:** If a waitlist user is promoted but no longer has a valid package or credits, they are skipped (the current implementation simply returns, leaving the slot open for manual handling or a background job).
2. **Background Job for Waitlist:** The current promotion logic is triggered synchronously during cancellation. In production, a background job (e.g., Hangfire) should process waitlists for classes that have expired.
3. **Package Deduction:** Credits are deducted immediately upon booking (as per requirements).
4. **Time zones:** All times are stored in UTC.
