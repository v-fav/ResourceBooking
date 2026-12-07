
using System.ComponentModel.DataAnnotations;

namespace ResourceBooking.Application.DTOs;

public sealed class BookingQueryParameters
{
    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 10;

    public int? ResourceId { get; set; }

    public int? UserId { get; set; }

    public string? Status { get; set; }

    public DateTimeOffset? DateFrom { get; set; }

    public DateTimeOffset? DateTo { get; set; }

    public string SortBy { get; set; } = "startTime";

    public string Order { get; set; } = "asc";
}
