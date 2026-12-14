using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc.Testing;
using ResourceBooking.Application.DTOs;

namespace ResourceBooking.Tests.Integration;

[Collection(IntegrationTestCollection.Name)]
public sealed class Stage6Tests(ResourceBookingWebApplicationFactory factory) : IntegrationTestBase(factory)
{
    protected override bool AuthenticateByDefault => false;
    private const string Password = "DemoPassword123";
    private static readonly DateTimeOffset Start = new(2027, 2, 1, 10, 0, 0, TimeSpan.Zero);

    private async Task<(int Id, TokenResponse Tokens)> Account(string name, string role = "client")
    {
        var email = name + "@example.test";
        using var response = await Client.PostAsJsonAsync("/auth/register", new { username = name, email, password = Password });
        response.EnsureSuccessStatusCode();
        var user = (await response.Content.ReadFromJsonAsync<UserDto>())!;
        if (role != "client")
            await InDb(db => db.Users.Where(u => u.Id == user.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.Role, role)));
        return (user.Id, await Login(name));
    }

    private async Task<TokenResponse> Login(string name)
    {
        using var response = await Client.PostAsJsonAsync("/auth/login", new { email = name + "@example.test", password = Password });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TokenResponse>())!;
    }

    private void As(TokenResponse? tokens) => Client.DefaultRequestHeaders.Authorization = tokens is null
        ? null : new AuthenticationHeaderValue("Bearer", tokens.AccessToken);

    private static object Resource(int owner, string name = "Stage6 room", string description = "Room") =>
        new { name, type = "Room", description, hourlyRate = 100, ownerId = owner };

    private async Task<int> CreateResource(int owner, string name = "Stage6 room", string description = "Room")
    {
        using var response = await Client.PostAsJsonAsync("/api/resources", Resource(owner, name, description));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ResourceResponseDto>())!.Id;
    }

    private static object Booking(int resource, int user, string status = "Pending") => new
    { resourceId = resource, userId = user, startTime = Start, endTime = Start.AddHours(1), status };

    [Fact]
    public async Task Catalog_RolesAndOwnership_ProtectDataAndPhotos()
    {
        var manager = await Account("manager", "manager");
        var other = await Account("other", "manager");
        var client = await Account("client");
        var admin = await Account("admin", "admin");
        Assert.Equal(HttpStatusCode.OK, (await Client.GetAsync("/api/resources")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Client.PostAsJsonAsync("/api/resources", Resource(manager.Id))).StatusCode);
        As(client.Tokens);
        Assert.Equal(HttpStatusCode.Forbidden, (await Client.PostAsJsonAsync("/api/resources", Resource(client.Id))).StatusCode);
        As(manager.Tokens);
        Assert.Equal(HttpStatusCode.Forbidden, (await Client.PostAsJsonAsync("/api/resources", Resource(other.Id))).StatusCode);
        var id = await CreateResource(manager.Id);
        var path = $"/api/resources/{id}";
        Assert.Equal(HttpStatusCode.NoContent, (await Client.PutAsJsonAsync(path, Resource(manager.Id, "Updated room"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Client.PutAsJsonAsync(path, Resource(other.Id))).StatusCode);
        As(other.Tokens);
        Assert.Equal(HttpStatusCode.Forbidden, (await Client.PutAsJsonAsync(path, Resource(other.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Client.DeleteAsync(path)).StatusCode);
        using var form = new MultipartFormDataContent();
        var image = new ByteArrayContent([137,80,78,71,13,10,26,10]);
        image.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(image, "photo", "test.png");
        Assert.Equal(HttpStatusCode.Forbidden, (await Client.PostAsync(path + "/photo", form)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Client.DeleteAsync(path + "/photo")).StatusCode);
        var saved = await InDb(db => db.Resources.SingleAsync(r => r.Id == id));
        Assert.Equal(manager.Id, saved.OwnerId);
        Assert.Equal("Updated room", saved.Name);
        Assert.Null(saved.PhotoFileName);
        As(admin.Tokens);
        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync(path)).StatusCode);
    }

    [Fact]
    public async Task Booking_ProtectsListDetailsStatusAndJob()
    {
        var manager = await Account("manager", "manager");
        var outsider = await Account("outsider", "manager");
        var client = await Account("client");
        var other = await Account("other");
        As(manager.Tokens);
        var resource = await CreateResource(manager.Id);
        As(outsider.Tokens);
        var anotherResource = await CreateResource(outsider.Id, "Other room");
        As(client.Tokens);
        Assert.Equal(HttpStatusCode.Forbidden, (await Client.PostAsJsonAsync("/api/bookings", Booking(resource, other.Id))).StatusCode);
        var response = await Client.PostAsJsonAsync("/api/bookings", Booking(resource, client.Id));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<CreateBookingResponse>())!;
        var path = $"/api/bookings/{created.Booking.Id}";
        Assert.Equal(HttpStatusCode.Forbidden, (await Client.PutAsJsonAsync(path, Booking(resource, client.Id, "Confirmed"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Client.GetAsync($"/jobs/{created.JobId}")).StatusCode);
        As(other.Tokens);
        var second = await Client.PostAsJsonAsync("/api/bookings", Booking(anotherResource, other.Id));
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Client.PutAsJsonAsync(path, Booking(resource, client.Id, "Cancelled"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Client.GetAsync($"/jobs/{created.JobId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Client.GetAsync($"/api/bookings?userId={client.Id}")).StatusCode);
        Assert.Single((await Client.GetFromJsonAsync<PagedResult<BookingResponseDto>>("/api/bookings"))!.Items);
        As(outsider.Tokens);
        Assert.Equal(HttpStatusCode.Forbidden, (await Client.GetAsync(path)).StatusCode);
        As(manager.Tokens);
        var page = (await Client.GetFromJsonAsync<PagedResult<BookingResponseDto>>($"/api/bookings?managedOwnerId={outsider.Id}"))!;
        Assert.Equal(created.Booking.Id, Assert.Single(page.Items).Id);
        Assert.Equal(1, page.TotalCount);
        Assert.Equal(HttpStatusCode.NoContent, (await Client.PutAsJsonAsync(path, Booking(resource, client.Id, "Confirmed"))).StatusCode);
        As(client.Tokens);
        Assert.Equal(HttpStatusCode.Forbidden, (await Client.DeleteAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Client.PutAsJsonAsync(path, Booking(resource, client.Id, "Cancelled"))).StatusCode);
        Assert.Equal("Cancelled", await InDb(db => db.Bookings.Where(b => b.Id == created.Booking.Id).Select(b => b.Status).SingleAsync()));
    }

    [Fact]
    public async Task ManagerRole_AdminOnly_Idempotent_AndOldTokensRejected()
    {
        var admin = await Account("admin", "admin");
        var client = await Account("client");
        var path = $"/api/users/{client.Id}/manager";
        As(client.Tokens);
        Assert.Equal(HttpStatusCode.Forbidden, (await Client.PutAsync(path, null)).StatusCode);
        As(admin.Tokens);
        Assert.Equal(HttpStatusCode.NoContent, (await Client.PutAsync(path, null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Client.PutAsync(path, null)).StatusCode);
        As(client.Tokens);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Client.GetAsync("/auth/me")).StatusCode);
        var promoted = await Login("client");
        As(promoted);
        Assert.Equal("manager", (await Client.GetFromJsonAsync<UserDto>("/auth/me"))!.Role);
        await CreateResource(client.Id);
        As(admin.Tokens);
        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync(path)).StatusCode);
        As(promoted);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Client.GetAsync("/auth/me")).StatusCode);
        As(null);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Client.PostAsJsonAsync("/auth/refresh", new { refreshToken = promoted.RefreshToken })).StatusCode);
        As(await Login("client"));
        Assert.Equal(HttpStatusCode.Forbidden, (await Client.PostAsJsonAsync("/api/resources", Resource(client.Id))).StatusCode);
    }

    [Fact]
    public async Task SearchAndHtml_KeepUserInputAsData()
    {
        var manager = await Account("manager", "manager");
        As(manager.Tokens);
        const string name = "O'Brien room";
        const string text = "<img src=x onerror=alert('XSS')>";
        var id = await CreateResource(manager.Id, name, text);
        await CreateResource(manager.Id, "Different room");
        var found = (await Client.GetFromJsonAsync<PagedResult<ResourceResponseDto>>("/api/resources?search=" + Uri.EscapeDataString("O'Brien")))!;
        Assert.Equal(id, Assert.Single(found.Items).Id);
        var injection = (await Client.GetFromJsonAsync<PagedResult<ResourceResponseDto>>("/api/resources?search=" + Uri.EscapeDataString("' OR 1=1 --")))!;
        Assert.Empty(injection.Items);
        Assert.Equal(text, (await Client.GetFromJsonAsync<ResourceResponseDto>($"/api/resources/{id}"))!.Description);
        Assert.Equal(text, await InDb(db => db.Resources.Where(r => r.Id == id).Select(r => r.Description).SingleAsync()));
        using var html = await Client.GetAsync($"/api/resources/{id}/card");
        Assert.Equal("text/html", html.Content.Headers.ContentType!.MediaType);
        Assert.True(html.Headers.Contains("Content-Security-Policy"));
        var body = await html.Content.ReadAsStringAsync();
        Assert.Contains("&lt;img", body);
        Assert.DoesNotContain("<img", body);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync("/api/resources/2147483647/card")).StatusCode);
    }

    [Fact]
    public async Task CorsAndHeaders_PreflightBeforeAuthentication_AndNoCookieAuthentication()
    {
        var client = await Account("client");
        using var http = Factory.CreateClient(new WebApplicationFactoryClientOptions
        { BaseAddress = new Uri("http://localhost:5162"), AllowAutoRedirect = false });
        using var redirect = await http.GetAsync("/health?probe=1");
        Assert.Equal(HttpStatusCode.TemporaryRedirect, redirect.StatusCode);
        Assert.Equal("https://localhost:7140/health?probe=1", redirect.Headers.Location!.AbsoluteUri);
        foreach (var origin in new[] { "http://localhost:3000", "http://localhost:3001" })
        {
            using var request = new HttpRequestMessage(HttpMethod.Options, "/api/bookings");
            request.Headers.Add("Origin", origin);
            request.Headers.Add("Access-Control-Request-Method", "GET");
            request.Headers.Add("Access-Control-Request-Headers", "authorization");
            using var response = await Client.SendAsync(request);
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Equal(origin.EndsWith(":3000"), response.Headers.Contains("Access-Control-Allow-Origin"));
            Assert.False(response.Headers.Contains("Access-Control-Allow-Credentials"));
        }
        foreach (var path in new[] { "/health", "/missing" })
        {
            using var response = await Client.GetAsync(path);
            Assert.Equal(path == "/health" ? HttpStatusCode.OK : HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
            Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
            Assert.Equal("strict-origin-when-cross-origin", response.Headers.GetValues("Referrer-Policy").Single());
        }
        using var forged = new HttpRequestMessage(HttpMethod.Post, "/api/bookings");
        forged.Headers.Add("Origin", "http://localhost:3001");
        forged.Headers.Add("Cookie", "accessToken=" + client.Tokens.AccessToken);
        forged.Content = JsonContent.Create(Booking(1, client.Id));
        Assert.Equal(HttpStatusCode.Unauthorized, (await Client.SendAsync(forged)).StatusCode);
        Assert.Equal(0, await InDb(db => db.Bookings.CountAsync()));
    }
}
