
using System.ComponentModel.DataAnnotations;
using ResourceBooking.Application.Validation;

namespace ResourceBooking.Application.DTOs;

public sealed class ResourceQueryParameters
{
    /// <summary>Page number starting at one.</summary>
    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    /// <summary>Number of items per page (1–100).</summary>
    [Range(1, 100)]
    public int PageSize { get; set; } = 10;

    /// <summary>Search resource name.</summary>
    [MaxLength(200), NoControlCharacters]
    public string? Search { get; set; }

    /// <summary>Filter by resource type.</summary>
    [MaxLength(50), NoControlCharacters]
    public string? Type { get; set; }

    /// <summary>Minimum hourly rate.</summary>
    public decimal? MinRate { get; set; }

    /// <summary>Maximum hourly rate.</summary>
    public decimal? MaxRate { get; set; }

    /// <summary>name, rate or type.</summary>
    [MaxLength(20), NoControlCharacters]
    public string SortBy { get; set; } = "name";

    /// <summary>asc or desc.</summary>
    [MaxLength(4), NoControlCharacters]
    public string Order { get; set; } = "asc";
}
