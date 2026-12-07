
using System.ComponentModel.DataAnnotations;

namespace ResourceBooking.Application.DTOs;

public sealed record UpdateBookingRequest(
    [property: Range(1, int.MaxValue)]
    int ResourceId,

    [property: Range(1, int.MaxValue)]
    int UserId,

    DateTimeOffset StartTime,

    DateTimeOffset EndTime,

    [property: Required]
    [property: RegularExpression("Pending|Confirmed|Cancelled")]
    string Status);
