using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using ResourceBooking.Application.DTOs;
using ResourceBooking.Application.Interfaces.Repositories;
using ResourceBooking.Domain.Entities;

namespace ResourceBooking.Tests.Unit;

public sealed class GoogleHandlerTests
{
    [Fact]
    public async Task AuthorizationCodeFlow_ReturnsLocalJwt_AndRejectsInvalidCallbacks()
    {
        // Real API pipeline + controlled provider + mocked repositories; no Docker or Google account.
        var auth = new Mock<IAuthRepository>();
        var users = new Mock<IUserRepository>();
        User? saved = null;
        auth.Setup(r => r.FindUserByGoogleIdAsync("verified-subject", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => saved);
        auth.Setup(r => r.FindUserByEmailAsync("verified@example.test", It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);
        auth.Setup(r => r.AddUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()))
            .Callback<User, CancellationToken>((u, _) =>
            {
                typeof(User).GetProperty(nameof(User.Id))!.SetValue(u, 42);
                saved = u;
            }).ReturnsAsync(true);
        auth.Setup(r => r.AddRefreshTokenAsync(It.IsAny<RefreshToken>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        auth.Setup(r => r.FindUserByIdAsync(42, It.IsAny<CancellationToken>())).ReturnsAsync(() => saved);
        users.Setup(r => r.GetByIdAsync(42, It.IsAny<CancellationToken>())).ReturnsAsync(() => saved);
        using var fake = new GoogleBackchannel();
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=unused;Uid=unused;",
                ["Jwt:Secret"] = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)),
                ["Google:Enabled"] = "true",
                ["Google:ClientId"] = "test-client",
                ["Google:ClientSecret"] = "test-only-placeholder"
            }));
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IAuthRepository>();
                services.RemoveAll<IUserRepository>();
                services.AddSingleton(auth.Object);
                services.AddSingleton(users.Object);
                services.PostConfigure<GoogleOptions>(GoogleDefaults.AuthenticationScheme,
                    o => o.Backchannel = new HttpClient(fake, false));
            });
        });
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false, HandleCookies = true
        });
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/auth/google/callback")).StatusCode);
        using var start = await client.GetAsync("/auth/google/login");
        Assert.Equal(HttpStatusCode.Redirect, start.StatusCode);
        var query = QueryHelpers.ParseQuery(start.Headers.Location!.Query);
        Assert.Equal("S256", query["code_challenge_method"].ToString());
        var callback = "/auth/google/callback?code=test-code&state=" + Uri.EscapeDataString(query["state"].ToString());
        using var completed = await client.GetAsync(callback);
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
        Assert.True(completed.Headers.CacheControl?.NoStore);
        Assert.Equal("no-referrer", completed.Headers.GetValues("Referrer-Policy").Single());
        var pair = (await completed.Content.ReadFromJsonAsync<TokenResponse>())!;
        Assert.True(fake.ReceivedVerifier);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", pair.AccessToken);
        var profile = (await client.GetFromJsonAsync<UserDto>("/auth/me"))!;
        Assert.Equal(42, profile.Id);
        Assert.Equal("client", profile.Role);
        client.DefaultRequestHeaders.Authorization = null;
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(callback)).StatusCode);
    }

    private sealed class GoogleBackchannel : HttpMessageHandler
    {
        public bool ReceivedVerifier { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (request.Method == HttpMethod.Post)
            {
                ReceivedVerifier = (await request.Content!.ReadAsStringAsync(ct)).Contains("code_verifier=");
                return new(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new { access_token = "provider-token", token_type = "Bearer", expires_in = 3600 })
                };
            }
            return new(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { sub = "verified-subject", email = "verified@example.test",
                    email_verified = true, name = "Verified User" })
            };
        }
    }
}
