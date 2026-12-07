using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ResourceBooking.Application.DTOs;

namespace ResourceBooking.Tests.Integration;

[Collection(IntegrationTestCollection.Name)]
public sealed class ResourceTests(ResourceBookingWebApplicationFactory factory) : IntegrationTestBase(factory)
{
    private static object Request(int ownerId, string name = "Desk", decimal rate = 100) => new { name, type = "Desk", description = "Workplace", hourlyRate = rate, ownerId };

    [Fact]
    public async Task ResourceCrud_PersistsChanges()
    {
        var seed = await SeedAsync();
        var response = await Client.PostAsJsonAsync("/api/resources", Request(seed.OwnerId));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var resource = (await response.Content.ReadFromJsonAsync<ResourceResponseDto>())!;
        Assert.Equal("Owner", resource.OwnerUsername);
        Assert.Equal(100m, resource.HourlyRate);
        Assert.EndsWith($"/api/resources/{resource.Id}", response.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.True(await InDb(db => db.Resources.AnyAsync(r => r.Id == resource.Id && r.Name == "Desk")));
        var page = await Client.GetFromJsonAsync<PagedResult<ResourceResponseDto>>("/api/resources?search=Desk&type=Desk&minRate=50&maxRate=150&sortBy=rate&order=desc&pageSize=1");
        Assert.Equal(resource.Id, Assert.Single(page!.Items).Id);
        Assert.Equal(HttpStatusCode.OK, (await Client.GetAsync(response.Headers.Location)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Client.PutAsJsonAsync($"/api/resources/{resource.Id}", Request(seed.OwnerId, "Updated", 150))).StatusCode);
        Assert.Equal("Updated", await InDb(db => db.Resources.Where(r => r.Id == resource.Id).Select(r => r.Name).SingleAsync()));
        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync($"/api/resources/{resource.Id}")).StatusCode);
        Assert.False(await InDb(db => db.Resources.AnyAsync(r => r.Id == resource.Id)));
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"/api/resources/{resource.Id}")).StatusCode);
    }

    [Fact]
    public async Task InvalidResources_NotPersisted()
    {
        var seed = await SeedAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await Client.PostAsJsonAsync("/api/resources", Request(seed.OwnerId, "x"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Client.PostAsJsonAsync("/api/resources", Request(seed.OwnerId, rate: -1))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Client.PostAsJsonAsync("/api/resources", Request(int.MaxValue))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Client.PutAsJsonAsync($"/api/resources/{seed.ResourceId}", Request(int.MaxValue))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.PutAsJsonAsync("/api/resources/2147483647", Request(seed.OwnerId))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.DeleteAsync("/api/resources/2147483647")).StatusCode);
        Assert.Equal(1, await InDb(db => db.Resources.CountAsync()));
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("maxRate=-1")]
    [InlineData("minRate=500&maxRate=10")]
    [InlineData("sortBy=unknown")]
    public async Task InvalidFilters_ReturnBadRequest(string query) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await Client.GetAsync("/api/resources?" + query)).StatusCode);

    [Fact]
    public async Task Swagger_DescribesMainEndpoints()
    {
        using var response = await Client.GetAsync("/swagger/v1/swagger.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var paths = doc.RootElement.GetProperty("paths");
        Assert.True(paths.TryGetProperty("/api/Resources", out _) || paths.TryGetProperty("/api/resources", out _));
        var photo = paths.EnumerateObject().Single(p => p.Name.EndsWith("/photo", StringComparison.OrdinalIgnoreCase)).Value;
        Assert.True(photo.GetProperty("post").GetProperty("requestBody").GetProperty("content").TryGetProperty("multipart/form-data", out _));
        Assert.True(photo.TryGetProperty("get", out _));
        Assert.True(photo.TryGetProperty("delete", out _));
        Assert.Equal(HttpStatusCode.OK, (await Client.GetAsync("/swagger/index.html")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Client.GetAsync("/health")).StatusCode);
    }
}
