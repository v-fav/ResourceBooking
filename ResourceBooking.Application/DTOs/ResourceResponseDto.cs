
namespace ResourceBooking.Application.DTOs;

public sealed record ResourceResponseDto(
    int Id,
    string Name,
    string Type,
    string? Description,
    string? PhotoUrl,
    decimal HourlyRate,
    int OwnerId,
    string OwnerUsername,
    int BookingCount);
