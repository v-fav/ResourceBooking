
using System.ComponentModel.DataAnnotations;

namespace ResourceBooking.Application.DTOs;

public sealed class ResourceQueryParameters
{
    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 10;

    public string? Search { get; set; }

    public string? Type { get; set; }

    public decimal? MinRate { get; set; }

    public decimal? MaxRate { get; set; }

    public string SortBy { get; set; } = "name";

    public string Order { get; set; } = "asc";
}
