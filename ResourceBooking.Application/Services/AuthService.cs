using System.Security.Cryptography;
using System.Text;
using ResourceBooking.Application.DTOs;
using ResourceBooking.Application.Interfaces.Repositories;
using ResourceBooking.Application.Interfaces.Services;
using ResourceBooking.Domain.Entities;

namespace ResourceBooking.Application.Services;

public sealed class AuthService(IAuthRepository repository, IJwtTokenService jwt)
{
    private static readonly string DummyHash = BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString("N"), 12);

    public async Task<UserDto?> RegisterAsync(RegisterRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        if (await repository.FindUserByEmailAsync(email, ct) is not null) return null;
        var user = new User
        {
            Username = request.Username.Trim(), Email = email, Role = "client",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password, 12)
        };
        return await repository.AddUserAsync(user, ct) ? ToDto(user) : null;
    }

    public async Task<TokenResponse?> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        // Passwords are never trimmed; only passwords supported by registration can match.
        if (!new Validation.PasswordAttribute().IsValid(request.Password)) return null;
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await repository.FindUserByEmailAsync(email, ct);
        var matches = BCrypt.Net.BCrypt.Verify(request.Password, user?.PasswordHash ?? DummyHash);
        if (!matches || user?.PasswordHash is null) return null;
        return await IssueTokensAsync(user, ct);
    }

    // Called exclusively by the Google middleware after validating the remote profile.
    // Null indicates an email conflict; accounts are never linked automatically.
    public async Task<TokenResponse?> GoogleLoginAsync(string googleId, string email, string? name, CancellationToken ct)
    {
        var user = await repository.FindUserByGoogleIdAsync(googleId, ct);
        if (user is null)
        {
            email = email.Trim().ToLowerInvariant();
            if (await repository.FindUserByEmailAsync(email, ct) is not null)
                return null;

            var username = new string((name ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim();
            if (string.IsNullOrWhiteSpace(username)) username = "Google user";
            if (username.Length > 100)
            {
                username = username[..100];
                if (char.IsHighSurrogate(username[^1])) username = username[..^1];
            }

            ct.ThrowIfCancellationRequested();
            var randomPassword = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
            user = new User
            {
                GoogleId = googleId, Email = email, Username = username, Role = "client",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(randomPassword, 12)
            };
            ct.ThrowIfCancellationRequested();
            if (!await repository.AddUserAsync(user, ct))
            {
                // A simultaneous first login may already have created this Google identity.
                user = await repository.FindUserByGoogleIdAsync(googleId, ct);
                if (user is null) return null;
            }
        }
        return await IssueTokensAsync(user, ct);
    }

    private async Task<TokenResponse> IssueTokensAsync(User user, CancellationToken ct)
    {
        var (raw, stored) = CreateRefreshToken(user.Id);
        var response = jwt.Create(user, raw);
        await repository.AddRefreshTokenAsync(stored, ct);
        return response;
    }

    public async Task<TokenResponse?> RefreshAsync(string rawToken, CancellationToken ct)
    {
        var stored = await repository.FindRefreshTokenAsync(HashToken(rawToken), ct);
        if (stored is null || stored.IsRevoked || stored.ExpiresAt <= DateTimeOffset.UtcNow || stored.User.PasswordHash is null)
            return null;
        var (raw, replacement) = CreateRefreshToken(stored.UserId);
        var response = jwt.Create(stored.User, raw);
        return await repository.RotateRefreshTokenAsync(stored, replacement, ct) ? response : null;
    }

    public Task LogoutAsync(int userId, string rawToken, CancellationToken ct) =>
        repository.RevokeRefreshTokenAsync(userId, HashToken(rawToken), ct);

    public async Task<UserDto?> GetUserAsync(int id, CancellationToken ct)
    {
        var user = await repository.FindUserByIdAsync(id, ct);
        return user is null ? null : ToDto(user);
    }

    private static (string Raw, RefreshToken Stored) CreateRefreshToken(int userId)
    {
        var raw = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var now = DateTimeOffset.UtcNow;
        return (raw, new RefreshToken
        {
            UserId = userId, TokenHash = HashToken(raw), CreatedAt = now, ExpiresAt = now.AddDays(30)
        });
    }

    private static string HashToken(string raw) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
    private static UserDto ToDto(User user) => new(user.Id, user.Username, user.Email, user.Role);
}
