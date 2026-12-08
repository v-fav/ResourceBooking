namespace ResourceBooking.Application.DTOs;

/// <summary>Informational hourly price estimate; UAH remains the stored billing currency.</summary>
public sealed record ResourcePriceDto(int ResourceId, decimal HourlyRateUah, string Currency,
    decimal? ConvertedHourlyRate, decimal? UahPerUnit, DateOnly? RateDate, string RateStatus);
