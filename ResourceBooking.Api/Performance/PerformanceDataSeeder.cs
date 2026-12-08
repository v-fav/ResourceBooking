using Microsoft.EntityFrameworkCore;
using ResourceBooking.Domain.Entities;
using ResourceBooking.Infrastructure.Persistence;

namespace ResourceBooking.Api.Performance;

public static class PerformanceDataSeeder
{
    public static async Task SeedAsync(AppDbContext db, CancellationToken token = default)
    {
        // Never run against the normal development or production database.
        if (db.Database.GetDbConnection().Database != "resourcebooking_perf")
            throw new InvalidOperationException("Seeder requires the separate resourcebooking_perf database.");
        if (await db.Bookings.AnyAsync(token) || await db.Resources.AnyAsync(token) || await db.Users.AnyAsync(token))
            throw new InvalidOperationException("Use a fresh, empty benchmark database; no rows are deleted automatically.");
        var owner = new User { Username = "Perf owner", Email = "perf-owner@example.test", Role = "manager" };
        var client = new User { Username = "Perf client", Email = "perf-client@example.test", Role = "client" };
        db.Users.AddRange(owner, client);
        await db.SaveChangesAsync(token);
        var resource = new Resource { Name = "Benchmark room", Type = "Room", OwnerId = owner.Id, HourlyRate = 250 };
        db.Resources.Add(resource);
        await db.SaveChangesAsync(token);
        var resourceId = resource.Id;
        var userId = client.Id;
        db.ChangeTracker.Clear();
        var start = new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
        const int batchSize = 1000;
        const int total = 100000;
        for (int offset = 0; offset < total; offset += batchSize)
        {
            var rows = Enumerable.Range(offset, batchSize).Select(n => new Booking
            {
                ResourceId = resourceId, UserId = userId, StartTime = start.AddMinutes(n * 2),
                EndTime = start.AddMinutes(n * 2 + 1), Status = n % 50 == 0 ? "Confirmed" : "Cancelled",
                CreatedAt = start
            });
            db.Bookings.AddRange(rows);
            await db.SaveChangesAsync(token);
            db.ChangeTracker.Clear();
            Console.WriteLine($"Seeded {offset + batchSize}/{total} bookings.");
        }
        Console.WriteLine($"Benchmark resource ID: {resourceId}; 100000 bookings, 2000 confirmed.");
    }
}
