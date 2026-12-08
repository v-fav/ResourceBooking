using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ResourceBooking.Application.DTOs;
using ResourceBooking.Domain.Entities;

namespace ResourceBooking.Tests.Integration;

[Collection(IntegrationTestCollection.Name)]
public sealed class BookingTests(ResourceBookingWebApplicationFactory factory) : IntegrationTestBase(factory)
{
    private static readonly DateTimeOffset Start = new(2027, 1, 10, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset End = Start.AddHours(2);
    private static object Request(int resource, int user) => new { resourceId = resource, userId = user, startTime = Start, endTime = End };

    [Fact]
    public async Task CreateReadUpdateDelete_PersistsChanges()
    {
        var seed = await SeedAsync();
        var response = await Client.PostAsJsonAsync("/api/bookings", Request(seed.ResourceId, seed.ClientId));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<CreateBookingResponse>())!;
        Assert.NotEqual(Guid.Empty, created.JobId);
        var booking = created.Booking;
        Assert.Equal("Pending", booking.Status);
        Assert.Equal("Client", booking.Username);
        Assert.Equal("Meeting room", booking.ResourceName);
        Assert.EndsWith($"/api/bookings/{booking.Id}", response.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.True(await InDb(db => db.Bookings.AnyAsync(b => b.Id == booking.Id && b.UserId == seed.ClientId)));
        Assert.Equal(HttpStatusCode.OK, (await Client.GetAsync(response.Headers.Location)).StatusCode);
        var page = await Client.GetFromJsonAsync<PagedResult<BookingResponseDto>>($"/api/bookings?resourceId={seed.ResourceId}&status=Pending&sortBy=endTime&order=desc&pageSize=1");
        Assert.Single(page!.Items);
        var update = await Client.PutAsJsonAsync($"/api/bookings/{booking.Id}", new { resourceId = seed.ResourceId, userId = seed.ClientId, startTime = Start, endTime = End, status = "Confirmed" });
        Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);
        Assert.Equal("Confirmed", await InDb(db => db.Bookings.Where(b => b.Id == booking.Id).Select(b => b.Status).SingleAsync()));
        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync($"/api/bookings/{booking.Id}")).StatusCode);
        Assert.Equal(0, await InDb(db => db.Bookings.CountAsync()));
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"/api/bookings/{booking.Id}")).StatusCode);
    }

    [Theory]
    [InlineData("Pending", 422)]
    [InlineData("Confirmed", 422)]
    [InlineData("Cancelled", 201)]
    public async Task TimeSlotAvailability_DependsOnExistingStatus(string status, int expected)
    {
        var seed = await SeedAsync();
        await InDb(async db =>
        {
            db.Bookings.Add(new Booking { ResourceId = seed.ResourceId, UserId = seed.OwnerId, StartTime = Start, EndTime = End, Status = status });
            return await db.SaveChangesAsync();
        });
        var response = await Client.PostAsJsonAsync("/api/bookings", Request(seed.ResourceId, seed.ClientId));
        Assert.Equal(expected, (int)response.StatusCode);
        Assert.Equal(expected == 201 ? 2 : 1, await InDb(db => db.Bookings.CountAsync()));
        if (expected == 201)
        {
            var result = (await response.Content.ReadFromJsonAsync<CreateBookingResponse>())!.Booking;
            Assert.True(await InDb(db => db.Bookings.AnyAsync(b => b.Id == result.Id && b.Status == "Pending")));
        }
        else Assert.Equal(expected, (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Status);
    }

    [Fact]
    public async Task Duplicate_ReturnsConflict_WithoutNewRow()
    {
        var seed = await SeedAsync();
        Assert.Equal(HttpStatusCode.Created, (await Client.PostAsJsonAsync("/api/bookings", Request(seed.ResourceId, seed.ClientId))).StatusCode);
        var response = await Client.PostAsJsonAsync("/api/bookings", Request(seed.ResourceId, seed.ClientId));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(409, (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Status);
        Assert.Equal(1, await InDb(db => db.Bookings.CountAsync()));
        Assert.Equal(HttpStatusCode.Conflict, (await Client.DeleteAsync($"/api/resources/{seed.ResourceId}")).StatusCode);
    }

    [Fact]
    public async Task InvalidPeriodAndMissingReferences_ReturnBadRequest()
    {
        var seed = await SeedAsync();
        var invalid = await Client.PostAsJsonAsync("/api/bookings", new { resourceId = seed.ResourceId, userId = seed.ClientId, startTime = End, endTime = Start });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(400, (await invalid.Content.ReadFromJsonAsync<ProblemDetails>())!.Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await Client.PostAsJsonAsync("/api/bookings", Request(int.MaxValue, seed.ClientId))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Client.PostAsJsonAsync("/api/bookings", Request(seed.ResourceId, int.MaxValue))).StatusCode);
        Assert.Equal(0, await InDb(db => db.Bookings.CountAsync()));
        Assert.Equal(HttpStatusCode.NotFound, (await Client.DeleteAsync("/api/bookings/2147483647")).StatusCode);
    }

    [Theory]
    [InlineData("pageSize=101")]
    [InlineData("sortBy=unknown")]
    [InlineData("dateFrom=2027-02-01&dateTo=2027-01-01")]
    public async Task InvalidFilters_ReturnBadRequest(string query)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await Client.GetAsync("/api/bookings?" + query)).StatusCode);
    }
}
