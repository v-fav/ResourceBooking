
using System.ComponentModel.DataAnnotations;

namespace ResourceBooking.Application.DTOs;

public sealed record CreateResourceRequest(
    [property: Required]
    [property: StringLength(100, MinimumLength = 2)]
    string Name,

    [property: Required]
    [property: StringLength(50, MinimumLength = 2)]
    string Type,

    [property: StringLength(1000)]
    string? Description,

    [property: Url]
    string? PhotoUrl,

    [property: Range(0, 1000000)]
    decimal HourlyRate,

    [property: Range(1, int.MaxValue)]
    int OwnerId);
