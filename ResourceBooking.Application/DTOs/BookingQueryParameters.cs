
using System.ComponentModel.DataAnnotations;
using ResourceBooking.Application.Validation;

namespace ResourceBooking.Application.DTOs;

public sealed class BookingQueryParameters
{
    /// <summary>Page number starting at one.</summary>
    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    /// <summary>Number of items per page (1–100).</summary>
    [Range(1, 100)]
    public int PageSize { get; set; } = 10;

    /// <summary>Filter by resource identifier.</summary>
    public int? ResourceId { get; set; }

    /// <summary>Filter by user identifier.</summary>
    public int? UserId { get; set; }

    // Set only by the controller from the authenticated manager's identity.
    public int? ManagedOwnerId { get; set; }

    /// <summary>Filter by booking status.</summary>
    [MaxLength(20), NoControlCharacters]
    public string? Status { get; set; }

    /// <summary>Earliest start date.</summary>
    public DateTimeOffset? DateFrom { get; set; }

    /// <summary>Latest start date.</summary>
    public DateTimeOffset? DateTo { get; set; }

    /// <summary>startTime, endTime or status.</summary>
    [MaxLength(20), NoControlCharacters]
    public string SortBy { get; set; } = "startTime";

    /// <summary>asc or desc.</summary>
    [MaxLength(4), NoControlCharacters]
    public string Order { get; set; } = "asc";
}
