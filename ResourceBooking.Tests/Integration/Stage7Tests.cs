using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ResourceBooking.Application.DTOs;

namespace ResourceBooking.Tests.Integration;

[Collection(IntegrationTestCollection.Name)]
public sealed class Stage7Tests(ResourceBookingWebApplicationFactory factory) : IntegrationTestBase(factory)
{
    private const string Password = "DemoPassword123";

    [Fact]
    public async Task GoogleDisabled_AndOrdinaryLoginStillAvailable()
    {
        using var response = await Client.GetAsync("/auth/google/login");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal(HttpStatusCode.OK, (await Client.GetAsync("/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Register_RejectsControlCharacters_IgnoresUnauthorizedFields_AndTrims()
    {
        using var invalid = await Client.PostAsJsonAsync("/auth/register",
            new { username = "Bad\nName", email = "bad@example.test", password = Password });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Contains("Username", await invalid.Content.ReadAsStringAsync());
        Assert.False(await InDb(db => db.Users.AnyAsync(u => u.Email == "bad@example.test")));

        using var registered = await Client.PostAsJsonAsync("/auth/register",
            new { username = "   Test User   ", email = "NEW@example.test", password = Password,
                role = "admin", googleId = "fake-google", passwordHash = "fake", id = 123 });
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        var saved = await InDb(db => db.Users.SingleAsync(u => u.Email == "new@example.test"));
        Assert.Equal("Test User", saved.Username);
        Assert.Equal("client", saved.Role);
        Assert.Null(saved.GoogleId);
        Assert.NotEqual(123, saved.Id);
        Assert.True(BCrypt.Net.BCrypt.Verify(Password, saved.PasswordHash!));
        Assert.Equal(HttpStatusCode.Unauthorized, (await Client.PostAsJsonAsync("/auth/login",
            new { email = saved.Email, password = Password + " " })).StatusCode);
    }

    [Fact]
    public async Task Resource_TrimsText_RejectsControlCharacters_AndIgnoresInternalFields()
    {
        var (owner, _, _) = await SeedAsync();
        using var response = await Client.PostAsJsonAsync("/api/resources",
            new { name = "  Stage7 room  ", type = "  Room  ", description = "  First\nSecond  ",
                hourlyRate = 100, ownerId = owner, photoFileName = "fake.png", id = 700 });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var resource = (await response.Content.ReadFromJsonAsync<ResourceResponseDto>())!;
        Assert.Equal("Stage7 room", resource.Name);
        Assert.Equal("Room", resource.Type);
        Assert.Equal("First\nSecond", resource.Description);
        var saved = await InDb(db => db.Resources.SingleAsync(r => r.Id == resource.Id));
        Assert.Null(saved.PhotoFileName);
        Assert.NotEqual(700, resource.Id);
        Assert.Equal(owner, saved.OwnerId);

        Assert.Equal(HttpStatusCode.BadRequest, (await Client.GetAsync("/api/resources?search=bad%0Aquery")).StatusCode);
        Assert.Single((await Client.GetFromJsonAsync<PagedResult<ResourceResponseDto>>(
            "/api/resources?search=%20Stage7%20"))!.Items);
        using var bad = await Client.PutAsJsonAsync($"/api/resources/{resource.Id}",
            new { name = "Bad\nName", type = "Room", hourlyRate = 100, ownerId = owner });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal("Stage7 room", await InDb(db => db.Resources.Where(r => r.Id == resource.Id)
            .Select(r => r.Name).SingleAsync()));
    }

    [Fact]
    public async Task LargeJson_Is413_AndMalformedJsonDoesNotRevealInternalTypes()
    {
        using var large = new StringContent("{\"padding\":\"" + new string('x', 1024 * 1024) + "\"}",
            Encoding.UTF8, "application/json");
        using var rejected = await Client.PostAsync("/auth/register", large);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, rejected.StatusCode);
        Assert.Contains("Request body too large", await rejected.Content.ReadAsStringAsync());
        using var invalid = new StringContent("{\"ownerId\":\"text-instead-of-number\"}",
            Encoding.UTF8, "application/json");
        using var bad = await Client.PostAsync("/api/resources", invalid);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        var body = await bad.Content.ReadAsStringAsync();
        Assert.DoesNotContain("System.Int32", body);
        Assert.DoesNotContain("StackTrace", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GoogleFlow_UsesPkce_RejectsInvalidState_AndReusesLocalAccount()
    {
        // A controlled provider simulates Google token/userinfo responses, no real credentials or network.
        var google = new FakeGoogleHandler();
        using var host = Factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Google:Enabled"] = "true",
                ["Google:ClientId"] = "test-client",
                ["Google:ClientSecret"] = "test-only-placeholder"
            }));
            builder.ConfigureServices(services => services.PostConfigure<GoogleOptions>(
                GoogleDefaults.AuthenticationScheme, options => options.Backchannel = new HttpClient(google, false)));
        });
        using var browser = host.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false, HandleCookies = true
        });

        Assert.Equal(HttpStatusCode.BadRequest, (await browser.GetAsync("/auth/google/callback")).StatusCode);

        async Task<string> Begin()
        {
            using var start = await browser.GetAsync("/auth/google/login");
            Assert.Equal(HttpStatusCode.Redirect, start.StatusCode);
            var query = QueryHelpers.ParseQuery(start.Headers.Location!.Query);
            Assert.Equal("S256", query["code_challenge_method"].ToString());
            Assert.Equal("code", query["response_type"].ToString());
            Assert.Equal("https://localhost/auth/google/callback", query["redirect_uri"].ToString());
            return "/auth/google/callback?code=test-code&state=" + Uri.EscapeDataString(query["state"].ToString());
        }

        var callback = await Begin();
        using var completed = await browser.GetAsync(callback);
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
        Assert.Equal("no-referrer", completed.Headers.GetValues("Referrer-Policy").Single());
        Assert.True(completed.Headers.CacheControl?.NoStore);
        var first = (await completed.Content.ReadFromJsonAsync<TokenResponse>())!;
        Assert.True(google.SawVerifier);
        browser.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", first.AccessToken);
        var profile = (await browser.GetFromJsonAsync<UserDto>("/auth/me"))!;
        Assert.Equal("client", profile.Role);
        browser.DefaultRequestHeaders.Authorization = null;
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.GetAsync(callback)).StatusCode);
        var account = await InDb(db => db.Users.SingleAsync(u => u.GoogleId == "google-subject"));
        Assert.Equal(profile.Id, account.Id);
        Assert.NotNull(account.PasswordHash);
        Assert.Equal(60, account.PasswordHash!.Length);
        await InDb(db => db.Users.Where(u => u.Id == account.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.Role, "manager")));

        using var repeated = await browser.GetAsync(await Begin());
        Assert.Equal(HttpStatusCode.OK, repeated.StatusCode);
        var second = (await repeated.Content.ReadFromJsonAsync<TokenResponse>())!;
        browser.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", second.AccessToken);
        var again = (await browser.GetFromJsonAsync<UserDto>("/auth/me"))!;
        Assert.Equal(profile.Id, again.Id);
        Assert.Equal("manager", again.Role);
        Assert.Equal(account.PasswordHash, await InDb(db => db.Users.Where(u => u.Id == profile.Id)
            .Select(u => u.PasswordHash).SingleAsync()));
        Assert.Equal(1, await InDb(db => db.Users.CountAsync(u => u.GoogleId == "google-subject")));
        browser.DefaultRequestHeaders.Authorization = null;
        using var refresh = await browser.PostAsJsonAsync("/auth/refresh", new { refreshToken = second.RefreshToken });
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.PostAsJsonAsync("/auth/refresh",
            new { refreshToken = second.RefreshToken })).StatusCode);

        google.Subject = "another-google";
        google.Email = "integration@example.test";
        Assert.Equal(HttpStatusCode.Conflict, (await browser.GetAsync(await Begin())).StatusCode);
        Assert.False(await InDb(db => db.Users.AnyAsync(u => u.GoogleId == "another-google")));
        google.Email = "unverified@example.test";
        google.Verified = false;
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.GetAsync(await Begin())).StatusCode);
        Assert.False(await InDb(db => db.Users.AnyAsync(u => u.Email == google.Email)));
    }

    private sealed class FakeGoogleHandler : HttpMessageHandler
    {
        public string Subject { get; set; } = "google-subject";
        public string Email { get; set; } = "google@example.test";
        public bool Verified { get; set; } = true;
        public bool SawVerifier { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (request.Method == HttpMethod.Post)
            {
                var payload = await request.Content!.ReadAsStringAsync(ct);
                SawVerifier = payload.Contains("code_verifier=", StringComparison.Ordinal);
                return new(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new { access_token = "fake-access", token_type = "Bearer", expires_in = 3600 })
                };
            }
            return new(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { sub = Subject, id = Subject, email = Email,
                    email_verified = Verified, name = "Google Test", given_name = "Google", family_name = "Test" })
            };
        }
    }
}
