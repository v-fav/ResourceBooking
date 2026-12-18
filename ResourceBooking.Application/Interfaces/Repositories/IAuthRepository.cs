using ResourceBooking.Domain.Entities;

namespace ResourceBooking.Application.Interfaces.Repositories;

public interface IAuthRepository
{
    Task<User?> FindUserByGoogleIdAsync(string googleId, CancellationToken ct);
    Task<User?> FindUserByEmailAsync(string email, CancellationToken ct);
    Task<User?> FindUserByIdAsync(int id, CancellationToken ct);
    Task<bool> AddUserAsync(User user, CancellationToken ct);
    Task AddRefreshTokenAsync(RefreshToken token, CancellationToken ct);
    Task<RefreshToken?> FindRefreshTokenAsync(string hash, CancellationToken ct);
    Task<bool> RotateRefreshTokenAsync(RefreshToken current, RefreshToken replacement, CancellationToken ct);
    Task RevokeRefreshTokenAsync(int userId, string hash, CancellationToken ct);
}
