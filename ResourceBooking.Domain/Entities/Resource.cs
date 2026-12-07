
namespace ResourceBooking.Domain.Entities;

public sealed class Resource
{
    public int Id { get; private set; }

    public string Name { get; set; } = string.Empty;

    public string Type { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string? PhotoUrl { get; set; }

    public string? PhotoFileName { get; set; }

    public decimal HourlyRate { get; set; }

    // Власник ресурсу
    public int OwnerId { get; set; }

    public User Owner { get; set; } = null!;

    // Бронювання цього ресурсу
    public ICollection<Booking> Bookings { get; set; } = [];
}
