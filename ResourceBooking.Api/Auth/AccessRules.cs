using System.Security.Claims;
using ResourceBooking.Domain.Entities;

namespace ResourceBooking.Api.Auth;

public static class AccessRules
{
    public const string Admin = "admin";
    public const string Manager = "manager";
    public const string Client = "client";
    public const string ManageResources = "ManageResources";
    public const string ManageUsers = "ManageUsers";

    public static int UserId(this ClaimsPrincipal user) => int.Parse(user.FindFirst("sub")!.Value);
    public static bool IsAdmin(this ClaimsPrincipal user) => user.IsInRole(Admin);
    public static bool CanManage(this ClaimsPrincipal user, Resource resource) =>
        user.IsAdmin() || (user.IsInRole(Manager) && resource.OwnerId == user.UserId());
    public static bool CanRead(this ClaimsPrincipal user, Booking booking) =>
        user.IsAdmin() || (user.IsInRole(Manager) && booking.Resource.OwnerId == user.UserId()) ||
        (user.IsInRole(Client) && booking.UserId == user.UserId());
}
