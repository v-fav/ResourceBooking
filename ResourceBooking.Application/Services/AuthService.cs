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
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await repository.FindUserByEmailAsync(email, ct);
        var matches = BCrypt.Net.BCrypt.Verify(request.Password, user?.PasswordHash ?? DummyHash);
        if (!matches || user?.PasswordHash is null) return null;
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
