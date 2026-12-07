using System.ComponentModel.DataAnnotations;

namespace ResourceBooking.Application.DTOs;

public sealed class UpdateResourceRequest
{
    /// <summary>Resource name.</summary>
    [Required]
    [StringLength(100, MinimumLength = 2)]
    public string Name { get; init; } = string.Empty;

    /// <summary>Resource type.</summary>
    [Required]
    [StringLength(50, MinimumLength = 2)]
    public string Type { get; init; } = string.Empty;

    /// <summary>Optional resource description.</summary>
    [StringLength(1000)]
    public string? Description { get; init; }

    /// <summary>Optional external photo URL; uploaded photos are managed by the photo endpoint.</summary>
    [Url]
    [StringLength(2048)]
    public string? PhotoUrl { get; init; }

    /// <summary>Price per hour.</summary>
    [Range(0, 1000000)]
    public decimal HourlyRate { get; init; }

    /// <summary>Existing owner identifier.</summary>
    [Range(1, int.MaxValue)]
    public int OwnerId { get; init; }

}
