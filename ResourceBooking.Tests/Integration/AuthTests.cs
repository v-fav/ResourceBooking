using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using ResourceBooking.Application.DTOs;

namespace ResourceBooking.Tests.Integration;

[Collection(IntegrationTestCollection.Name)]
public sealed class AuthTests(ResourceBookingWebApplicationFactory factory) : IntegrationTestBase(factory)
{
    protected override bool AuthenticateByDefault => false;
    private const string Email = "auth@example.test";
    private const string Password = "DemoPassword123";

    private Task<HttpResponseMessage> Register(string email = Email, string password = Password) =>
        Client.PostAsJsonAsync("/auth/register", new { username = "Auth User", email, password, role = "admin" });

    private async Task<TokenResponse> Login(string email = Email)
    {
        using var response = await Client.PostAsJsonAsync("/auth/login", new { email, password = Password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore == true);
        return (await response.Content.ReadFromJsonAsync<TokenResponse>())!;
    }

    private void Bearer(string? token) => Client.DefaultRequestHeaders.Authorization =
        token is null ? null : new AuthenticationHeaderValue("Bearer", token);

    private Task<HttpResponseMessage> Refresh(string token) =>
        Client.PostAsJsonAsync("/auth/refresh", new { refreshToken = token });

    [Fact]
    public async Task Register_HashesPassword_NormalizesEmail_IgnoresRole_AndRejectsDuplicate()
    {
        using var response = await Register("AUTH@EXAMPLE.TEST");
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var json = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
        var profile = (await response.Content.ReadFromJsonAsync<UserDto>())!;
        Assert.Equal("client", profile.Role);
        Assert.Equal(Email, profile.Email);
        var user = await InDb(db => db.Users.SingleAsync());
        Assert.NotEqual(Password, user.PasswordHash);
        Assert.True(BCrypt.Net.BCrypt.Verify(Password, user.PasswordHash!));
        Assert.Equal(HttpStatusCode.Conflict, (await Register()).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Register("bad@example.test", "weak")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Register("not-an-email")).StatusCode);
    }

    [Fact]
    public async Task Register_ConcurrentDuplicate_OnlyOneSucceeds()
    {
        var responses = await Task.WhenAll(Register(), Register());
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(1, await InDb(db => db.Users.CountAsync()));
    }

    [Fact]
    public async Task Login_RejectsUnknownWrongAndLegacyUsers_AndProtectsEndpoints()
    {
        await Register();
        await SeedAsync();
        foreach (var email in new[] { "unknown@example.test", "owner@example.test", Email })
        {
            using var bad = await Client.PostAsJsonAsync("/auth/login", new { email, password = "WrongPassword123" });
            Assert.Equal(HttpStatusCode.Unauthorized, bad.StatusCode);
        }
        Assert.Equal(HttpStatusCode.OK, (await Client.GetAsync("/api/resources")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Client.GetAsync("/api/bookings")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Client.GetAsync("/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Client.PostAsJsonAsync("/api/resources", new { name = "Room" })).StatusCode);
        var tokens = await Login();
        Assert.Equal(900, tokens.ExpiresIn);
        Bearer(tokens.RefreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Client.GetAsync("/auth/me")).StatusCode);
        Bearer("invalid.jwt.token");
        Assert.Equal(HttpStatusCode.Unauthorized, (await Client.GetAsync("/auth/me")).StatusCode);
        Bearer(tokens.AccessToken);
        var me = (await Client.GetFromJsonAsync<UserDto>("/auth/me"))!;
        Assert.Equal(Email, me.Email);
        Assert.Equal(HttpStatusCode.OK, (await Client.GetAsync("/api/bookings")).StatusCode);
        var stored = await InDb(db => db.RefreshTokens.SingleAsync());
        Assert.Equal(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(tokens.RefreshToken))), stored.TokenHash);
    }

    [Fact]
    public async Task Refresh_RotatesOnce_LogoutRevokesOnlyCurrentSession()
    {
        await Register();
        var first = await Login();
        var independent = await Login();
        var result = await Refresh(first.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        Assert.True(result.Headers.CacheControl?.NoStore == true);
        var second = (await result.Content.ReadFromJsonAsync<TokenResponse>())!;
        Assert.NotEqual(first.AccessToken, second.AccessToken);
        Assert.NotEqual(first.RefreshToken, second.RefreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Refresh(first.RefreshToken)).StatusCode);
        Bearer(second.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await Client.GetAsync("/auth/me")).StatusCode);
        Bearer(null);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Client.PostAsJsonAsync("/auth/logout", new { refreshToken = second.RefreshToken })).StatusCode);
        Bearer(second.AccessToken);
        for (int i = 0; i < 2; i++)
            Assert.Equal(HttpStatusCode.NoContent, (await Client.PostAsJsonAsync("/auth/logout", new { refreshToken = second.RefreshToken })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Client.GetAsync("/auth/me")).StatusCode);
        Bearer(null);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Refresh(second.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Refresh(independent.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task ConcurrentRefresh_OnlyOneReplacement_AndExpiredTokenRejected()
    {
        await Register();
        var pair = await Login();
        var results = await Task.WhenAll(Refresh(pair.RefreshToken), Refresh(pair.RefreshToken));
        Assert.Single(results, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Unauthorized);
        Assert.Equal(1, await InDb(db => db.RefreshTokens.CountAsync(t => !t.IsRevoked)));
        var next = (await results.Single(r => r.StatusCode == HttpStatusCode.OK).Content.ReadFromJsonAsync<TokenResponse>())!;
        await InDb(db => db.RefreshTokens.Where(t => !t.IsRevoked)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.ExpiresAt, DateTimeOffset.UtcNow.AddMinutes(-1))));
        Assert.Equal(HttpStatusCode.Unauthorized, (await Refresh(next.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Refresh("unknown-token")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Refresh("")).StatusCode);
    }

    [Fact]
    public async Task AccessToken_RejectsExpiredWrongIssuerAndWrongSignature()
    {
        await Register();
        var valid = await Login();
        var user = await InDb(db => db.Users.SingleAsync());
        var configuration = Factory.Services.GetRequiredService<IConfiguration>();
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(configuration["Jwt:Secret"]!));
        var wrongKey = new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32));
        var now = DateTime.UtcNow;
        string MakeToken(string issuer, SymmetricSecurityKey signingKey, DateTime expiry) =>
            new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(issuer: issuer,
                claims: [new Claim("sub", user.Id.ToString())], notBefore: now.AddMinutes(-5),
                expires: expiry, signingCredentials: new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256)));
        foreach (var invalid in new[]
        {
            MakeToken("ResourceBooking", key, now.AddMinutes(-1)),
            MakeToken("OtherIssuer", key, now.AddMinutes(5)),
            MakeToken("ResourceBooking", wrongKey, now.AddMinutes(5))
        })
        {
            Bearer(invalid);
            Assert.Equal(HttpStatusCode.Unauthorized, (await Client.GetAsync("/auth/me")).StatusCode);
        }
        Bearer(valid.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await Client.GetAsync("/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Logout_CannotRevokeAnotherUsersRefreshToken()
    {
        await Register();
        await Register("other@example.test");
        var first = await Login();
        var other = await Login("other@example.test");
        Bearer(first.AccessToken);
        Assert.Equal(HttpStatusCode.NoContent, (await Client.PostAsJsonAsync("/auth/logout", new { refreshToken = other.RefreshToken })).StatusCode);
        Bearer(null);
        Assert.Equal(HttpStatusCode.OK, (await Refresh(other.RefreshToken)).StatusCode);
    }
}
