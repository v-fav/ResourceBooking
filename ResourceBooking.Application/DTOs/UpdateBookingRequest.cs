using System.ComponentModel.DataAnnotations;

namespace ResourceBooking.Application.DTOs;

public sealed class UpdateBookingRequest
{
    /// <summary>Existing resource identifier.</summary>
    [Range(1, int.MaxValue)]
    public int ResourceId { get; init; }

    /// <summary>Existing user identifier.</summary>
    [Range(1, int.MaxValue)]
    public int UserId { get; init; }

    /// <summary>Start of the booking period.</summary>
    [System.Text.Json.Serialization.JsonRequired]
    public DateTimeOffset StartTime { get; init; }

    /// <summary>End of the booking period; must be after StartTime.</summary>
    [System.Text.Json.Serialization.JsonRequired]
    public DateTimeOffset EndTime { get; init; }

    /// <summary>Pending, Confirmed or Cancelled.</summary>
    [Required]
    [RegularExpression("Pending|Confirmed|Cancelled")]
    public string Status { get; init; } = string.Empty;

}
