using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using ResourceBooking.Application.Interfaces.Repositories;
using ResourceBooking.Domain.Entities;
using ResourceBooking.Infrastructure.Persistence;

namespace ResourceBooking.Infrastructure.Repositories;

public sealed class AuthRepository(AppDbContext db) : IAuthRepository
{
    public Task<User?> FindUserByGoogleIdAsync(string googleId, CancellationToken ct) =>
        db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.GoogleId == googleId, ct);

    public Task<User?> FindUserByEmailAsync(string email, CancellationToken ct) =>
        db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Email == email, ct);

    public Task<User?> FindUserByIdAsync(int id, CancellationToken ct) =>
        db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id, ct);

    public async Task<bool> AddUserAsync(User user, CancellationToken ct)
    {
        db.Users.Add(user);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is MySqlException { Number: 1062 })
        {
            db.Entry(user).State = EntityState.Detached;
            return false;
        }
        return true;
    }

    public async Task AddRefreshTokenAsync(RefreshToken token, CancellationToken ct)
    {
        db.RefreshTokens.Add(token);
        await db.SaveChangesAsync(ct);
    }

    public Task<RefreshToken?> FindRefreshTokenAsync(string hash, CancellationToken ct) =>
        db.RefreshTokens.Include(t => t.User).SingleOrDefaultAsync(t => t.TokenHash == hash, ct);

    public async Task<bool> RotateRefreshTokenAsync(RefreshToken current, RefreshToken replacement, CancellationToken ct)
    {
        current.IsRevoked = true;
        db.RefreshTokens.Add(replacement);
        // Both changes belong to a single relational SaveChanges transaction.
        // IsRevoked is a concurrency token, so a second request cannot rotate the same token.
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return false; }
        return true;
    }

    public async Task RevokeRefreshTokenAsync(int userId, string hash, CancellationToken ct)
    {
        await db.RefreshTokens.Where(t => t.UserId == userId && t.TokenHash == hash && !t.IsRevoked)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.IsRevoked, true), ct);
    }
}
