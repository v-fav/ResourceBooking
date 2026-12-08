namespace ResourceBooking.Application.DTOs;

/// <summary>Created booking and the independent confirmation job identifier.</summary>
public sealed record CreateBookingResponse(BookingResponseDto Booking, Guid JobId);
