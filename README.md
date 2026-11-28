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

## TestCase
Follwing is test cases for booking calss. Use given seeds data and below palyload.
- **Test Case 1: Happy Path (Successful Booking) **
POST /api/bookings
{
  "userId": 1,
  "scheduleId": 1,
  "userPackageId": 1
}
---
- ** Test Case 2: Overlapping Timetable Schedules **
POST /api/bookings
{
  "userId": 1,
  "scheduleId": 2,
  "userPackageId": 1
}
---
** Test Case 3: Insufficient Credits **
POST /api/bookings
{
  "userId": 3,
  "scheduleId": 1,
  "userPackageId": 3
}
---

- ** Test Case 4: Expired Package **
POST /api/bookings
{
  "userId": 2,
  "scheduleId": 1,
  "userPackageId": 2
}
---
- ** Test Case 5: Wrong Business Package Match**
POST /api/bookings
{
  "userId": 4,
  "scheduleId": 1,
  "userPackageId": 4
}
---
- ** Test Case 6: Full Schedule **
POST /api/bookings
{
  "userId": 5,
  "scheduleId": 3,
  "userPackageId": 5
}
---


- ** Test Case 7: Waitlist **
POST /api/bookings
method : POST /api/waitlist
{
  "userId": 5,
  "scheduleId": 3,
  "userPackageId": 5
}
---

- ** Test Case 7: Late Cancellation (No Refund)**
POST /api/bookings
{
  "userId": 1,
  "scheduleId": 4,
  "userPackageId": 1
}

{
  "userId": 1,
  "bookingId": <new_booking_id>
}

---

- ** Test Case 8: Waitlist Promotion (via Hangfire Background Job)**
Goal: Verify that cancelling a booking promotes the first user on the waitlist.

Sequence is important here!

Cancel the HIIT Blast Booking: User 1 has a seeded confirmed booking for the "HIIT Blast" class (ScheduleId = 3).

Go to your database and find the bookingId where ScheduleId = 3 and UserId = 1.

Go to POST /api/bookings/cancel and cancel it.

Wait 1-2 minutes. Hangfire's recurring job (waitlist-promoter) is configured to run every minute.

Check Hangfire Dashboard: Go to https://localhost:{port}/hangfire. You should see a successful PromoteWaitlistedUsers job execution.

Verify Promotion:

Check the WaitlistEntries table. User 5's status should now be 2 (Promoted).

Check the Bookings table. A new booking should exist for UserId = 5 and ScheduleId = 3.

Check the UserPackages table. User 5's credits should have dropped by 1.
----

- ** Test Case 9: Concurrent Bookings (Overbooking Prevention) **
Goal: Verify that multiple simultaneous requests do not overbook a class.

Ensure "Morning Yoga" (ScheduleId = 1) has enough open slots (e.g., 15 capacity, 12 booked = 3 slots left).

Open Postman. Create a new collection and add a POST /api/bookings request.

Use the payload:

json
{
  "userId": 1, 
  "scheduleId": 1,
  "userPackageId": 1
}
Use the Postman Runner (or duplicate the request 10 times) and fire all 10 requests simultaneously.

Expected Result: Only the number of requests equal to the available slots will succeed. The rest will receive a "Schedule is full" error.
The BookedCount in the DB should never exceed Capacity.

## database

- ** Schmea ** : Add schema in both sql and svg formats under 'database' directory
- ** Seeds ** : While Api run, seeds will be created automatically. And aslo add queries for creating seeds under 'database' directory.
