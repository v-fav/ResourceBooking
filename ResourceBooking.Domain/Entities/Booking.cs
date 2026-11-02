
namespace ResourceBooking.Domain.Entities;

public sealed class Booking
{
    public int Id { get; private set; }

    public int ResourceId { get; set; }

    public Resource Resource { get; set; } = null!;

    public int UserId { get; set; }

    public User User { get; set; } = null!;

    public DateTimeOffset StartTime { get; set; }

    public DateTimeOffset EndTime { get; set; }

    // Pending, Confirmed, Cancelled
    public string Status { get; set; } = "Pending";

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
