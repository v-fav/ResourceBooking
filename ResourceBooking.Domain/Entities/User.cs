
namespace ResourceBooking.Domain.Entities;

public sealed class User
{
    public int Id { get; private set; }

    public string Username { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string? GoogleId { get; set; }

    // Null for legacy/demo users without login credentials.
    public string? PasswordHash { get; set; }

    // admin, manager, client
    public string Role { get; set; } = "client";

    // Ресурси, якими керує користувач
    public ICollection<Resource> Resources { get; set; } = [];

    // Бронювання, створенні користувачем
    public ICollection<Booking> Bookings { get; set; } = [];
}
