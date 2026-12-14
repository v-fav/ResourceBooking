using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ResourceBooking.Api.Auth;
using ResourceBooking.Infrastructure.Persistence;

namespace ResourceBooking.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Policy = AccessRules.ManageUsers)]
public sealed class UsersController(AppDbContext db) : ControllerBase
{
    /// <summary>Grant the manager role to a client. Admin accounts are managed outside the API.</summary>
    [HttpPut("{id:int}/manager")]
    [ProducesResponseType(204)]
    [ProducesResponseType(404)]
    [ProducesResponseType(409)]
    public Task<IActionResult> GrantManager(int id, CancellationToken ct) => ChangeRole(id, AccessRules.Manager, ct);

    /// <summary>Remove the manager role, reverting the account to client and revoking refresh tokens.</summary>
    [HttpDelete("{id:int}/manager")]
    [ProducesResponseType(204)]
    [ProducesResponseType(404)]
    [ProducesResponseType(409)]
    public Task<IActionResult> RemoveManager(int id, CancellationToken ct) => ChangeRole(id, AccessRules.Client, ct);

    private async Task<IActionResult> ChangeRole(int id, string role, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == id, ct);
        if (user is null) return NotFound();
        if (user.Role == AccessRules.Admin || user.PasswordHash is null)
            return Problem(title: "Role cannot be changed for this account", statusCode: 409);
        if (user.Role != role)
        {
            user.Role = role;
            await db.SaveChangesAsync(ct);
            if (role == AccessRules.Client)
                await db.RefreshTokens.Where(t => t.UserId == id && !t.IsRevoked)
                    .ExecuteUpdateAsync(set => set.SetProperty(t => t.IsRevoked, true), ct);
        }
        await transaction.CommitAsync(ct);
        return NoContent();
    }
}
