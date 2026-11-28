## Setup Instructions
  ## Prerequisites
   1. .Net SDK 10
   2. .Dokcer Desktop
1. Clone the repository.
2. Ensure Docker is running (for MySQL and Redis).
3. Run `docker-compose up -d` (if you created a compose file) or ensure local MySQL/Redis instances are running.
4. Update the connection strings in `appsettings.json` if necessary.
5. Run `dotnet ef database update` in the `Rezerv.Infrastructure` directory.
6. Run the API: `dotnet run --project Rezerv.Api`.
7. Navigate to `https://localhost:{port}/swagger` to test the endpoints.
8. Run `dotnet test` (To run all unit test)

## Architecture
This solution follows **Clean Architecture** principles:
- **Rezerv.Domain:** Contains core entities (Booking, UserPackage) and Enums. No external dependencies.
- **Rezerv.Application:** Contains DTOs, Interfaces, and Service definitions (business rules).
- **Rezerv.Infrastructure:** Contains EF Core DbContext, database migrations, Redis implementations, and Service implementations.
- **Rezerv.Api:** The presentation layer exposing REST endpoints via Controllers.

## Concurrency Strategy (Redis Distributed Lock)
Concurrency Strategy (Redis Distributed Lock)
To prevent overbooking when multiple users book simultaneously, I used a Triple-Layer Concurrency Strategy:
- **Layer 1 (User Lock)** A Redis lock is acquired for lock:user:{id} to prevent a single user from sending overlapping booking requests at the exact same millisecond.
- **Layer 2 (Schedule Lock)** A Redis lock is acquired for lock:schedule:{id}. Locks are always acquired in a fixed order (User first, then Schedule) to prevent deadlocks.
		 The lock has a TTL of 10 seconds, and users wait up to 5 seconds before failing gracefully. It is released using a Lua script to ensure only the lock owner can delete it.
- **Layer 3**(Atomic Database Update): As a safety net against Redis failure or network partitions, the database uses atomic ExecuteUpdateAsync queries (e.g., WHERE BookedCount < Capacity).
Even if two requests bypass the lock, the database guarantees that overbooking and negative credits are physically impossible.
Tradeoff: This serializes bookings for a single schedule and a single user. Users booking different schedules are not blocked by each other.

## Caching Strategy (Redis)
- The `GET /api/timetable` endpoint uses the **Cache-Aside Pattern**.
- The response is cached in Redis for 5 minutes.
- When a booking is made or cancelled, the cache for that business and date is invalidated (deleted) to ensure data consistency.
- **Tradeoff:** Reduces database load significantly for read-heavy endpoints, but introduces a 5-minute staleness window if the cache is not explicitly invalidated.

## Assumptions Made
1. **Waitlist Promotion:** If a waitlist user is promoted but no longer has a valid package or credits (e.g., they spent them while waiting), they are marked as Cancelled in the waitlist, and the background job automatically promotes the next user in the FIFO queue.
2. **Background Job for Waitlist:** Waitlist promotion is completely decoupled from the Cancellation API to adhere to the Single Responsibility Principle. A Hangfire Recurring Job runs every 1 minute to scan for open slots and process the waitlist asynchronously.
3. **Package Deduction:** Credits are deducted immediately upon a successful booking (as per requirements), and only refunded if cancelled more than 4 hours before the class starts.
4. **Time zones:** All times are stored in UTC.

## Background job
- Create Hangfire job for WaitList Promotion
- Create Hangfire job for Clean up Expired Wiatlist
** For testing , can user queries for data preparation under 'document' directory 

## TestCase
- Test case can be checked under 'document' directory named as TestCase

## Seeds Data Query
** Schmea ** : Add schema in both sql and svg formats under 'database' directory
** Seeds ** : While Api run, seeds will be created automatically. And aslo add queries for creating seeds under 'database' directory