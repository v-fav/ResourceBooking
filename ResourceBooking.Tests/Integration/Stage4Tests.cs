using Microsoft.AspNetCore.Hosting;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ResourceBooking.Api.Background;
using ResourceBooking.Application.DTOs;
using ResourceBooking.Domain.Entities;

namespace ResourceBooking.Tests.Integration;

[Collection(IntegrationTestCollection.Name)]
public sealed class Stage4Tests(ResourceBookingWebApplicationFactory factory) : IntegrationTestBase(factory)
{
    [Fact]
    public async Task Booking_ReturnsBeforeSenderFinishes_AndJobEventuallyDone()
    {
        var seed = await SeedAsync();
        var sender = new GatedSender();
        using var host = Factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<IBookingConfirmationSender>();
            services.AddSingleton<IBookingConfirmationSender>(sender);
        }));
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Authorization = Client.DefaultRequestHeaders.Authorization;
        try
        {
            var start = new DateTimeOffset(2027, 1, 1, 10, 0, 0, TimeSpan.Zero);
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            using var response = await client.PostAsJsonAsync("/api/bookings", new
            { resourceId = seed.ResourceId, userId = seed.ClientId, startTime = start, endTime = start.AddHours(1) }, deadline.Token);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var created = (await response.Content.ReadFromJsonAsync<CreateBookingResponse>(cancellationToken: deadline.Token))!;
            Assert.NotEqual(Guid.Empty, created.JobId);
            Assert.True(await InDb(db => db.Bookings.AnyAsync(b => b.Id == created.Booking.Id)));
            await sender.Entered.Task.WaitAsync(deadline.Token);
            Assert.False(sender.Release.Task.IsCompleted);
            var path = $"/jobs/{created.JobId}";
            Assert.Equal("processing", (await client.GetFromJsonAsync<JobStatusDto>(path, deadline.Token))!.Status);
            sender.Release.TrySetResult(true);
            JobStatusDto? state;
            do
            {
                state = await client.GetFromJsonAsync<JobStatusDto>(path, deadline.Token);
                if (state?.Status != "done") await Task.Delay(10, deadline.Token);
            } while (state?.Status != "done");
            Assert.Equal("done", state.Status);
            using var missing = await client.GetAsync($"/jobs/{Guid.NewGuid()}", deadline.Token);
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
            Assert.Equal(404, (await missing.Content.ReadFromJsonAsync<ProblemDetails>(cancellationToken: deadline.Token))!.Status);
        }
        finally { sender.Release.TrySetResult(true); }
    }

    [Theory]
    [InlineData("USD", "success")]
    [InlineData("ZZZ", "notFound")]
    [InlineData("EUR", "unavailable")]
    public async Task Price_UsesProvider_WithoutChangingStoredPrice(string currency, string status)
    {
        var seed = await SeedAsync();
        var quote = (await Client.GetFromJsonAsync<ResourcePriceDto>($"/api/resources/{seed.ResourceId}/price?currency={currency}"))!;
        Assert.Equal(250m, quote.HourlyRateUah);
        Assert.Equal(status, quote.RateStatus);
        Assert.Equal(currency == "USD" ? (decimal?)6.25m : null, quote.ConvertedHourlyRate);
        Assert.Equal(250m, await InDb(db => db.Resources.Where(r => r.Id == seed.ResourceId).Select(r => r.HourlyRate).SingleAsync()));
    }

    [Fact]
    public async Task ProjectedResourceList_CountsBookings_AndKeepsPagination()
    {
        var seed = await SeedAsync();
        var start = new DateTimeOffset(2027, 1, 1, 10, 0, 0, TimeSpan.Zero);
        await InDb(async db =>
        {
            db.Bookings.AddRange(Enumerable.Range(0, 3).Select(n => new Booking
            { ResourceId = seed.ResourceId, UserId = seed.ClientId, StartTime = start.AddHours(n), EndTime = start.AddHours(n + 1) }));
            return await db.SaveChangesAsync();
        });
        var page = (await Client.GetFromJsonAsync<PagedResult<ResourceResponseDto>>("/api/resources?pageSize=1"))!;
        Assert.Equal(3, Assert.Single(page.Items).BookingCount);
        var bookings = (await Client.GetFromJsonAsync<PagedResult<BookingResponseDto>>($"/api/bookings?resourceId={seed.ResourceId}&sortBy=startTime&pageSize=2"))!;
        Assert.Equal(3, bookings.TotalCount);
        Assert.Equal(2, bookings.Items.Count);
        Assert.True(bookings.Items[0].StartTime < bookings.Items[1].StartTime);
    }

    private sealed class GatedSender : IBookingConfirmationSender
    {
        public TaskCompletionSource<bool> Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<bool> Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async Task SendAsync(int bookingId, CancellationToken token)
        {
            Entered.TrySetResult(true);
            await Release.Task.WaitAsync(token);
        }
    }
}
