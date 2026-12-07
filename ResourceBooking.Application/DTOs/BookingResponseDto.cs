
namespace ResourceBooking.Application.DTOs;

public sealed record BookingResponseDto(
    int Id,
    int ResourceId,
    string ResourceName,
    int UserId,
    string Username,
    DateTimeOffset StartTime,
    DateTimeOffset EndTime,
    string Status,
    DateTimeOffset CreatedAt);
