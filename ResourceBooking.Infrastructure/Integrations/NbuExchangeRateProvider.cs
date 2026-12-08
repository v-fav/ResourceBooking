using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ResourceBooking.Application.Interfaces.Integrations;

namespace ResourceBooking.Infrastructure.Integrations;

public sealed class NbuExchangeRateProvider(HttpClient http, IMemoryCache cache,
    IOptions<ExchangeRateOptions> options, ILogger<NbuExchangeRateProvider> logger) : IExchangeRateProvider
{
    public async Task<ExchangeRateResult> GetRateAsync(string currency, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        currency = currency.Trim().ToUpperInvariant();
        if (currency == "UAH") return new(ExchangeRateStatus.Success, 1m);
        var key = "nbu-rate:" + currency;
        if (cache.TryGetValue<ExchangeRateResult>(key, out var cached) && cached is not null) return cached;
        try
        {
            // Request current official rate, not a payment or bank card conversion.
            using var response = await http.GetAsync("exchangenew?json&valcode=" + Uri.EscapeDataString(currency), cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("NBU returned HTTP {Status}.", (int)response.StatusCode);
                return new(ExchangeRateStatus.Unavailable);
            }
            var rows = await response.Content.ReadFromJsonAsync<NbuRow[]>(cancellationToken: cancellationToken);
            if (rows is null) return new(ExchangeRateStatus.Unavailable);
            if (rows.Length == 0)
            {
                var missing = new ExchangeRateResult(ExchangeRateStatus.NotFound);
                cache.Set(key, missing, TimeSpan.FromMinutes(options.Value.NegativeCacheMinutes));
                return missing;
            }
            var row = rows.FirstOrDefault(r => r is not null && string.Equals(r.Currency, currency, StringComparison.OrdinalIgnoreCase));
            if (row is null || row.Rate is null or < 0.00000001m || !DateOnly.TryParseExact(row.Date, "dd.MM.yyyy",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                return new(ExchangeRateStatus.Unavailable);
            var result = new ExchangeRateResult(ExchangeRateStatus.Success, row.Rate, date);
            cache.Set(key, result, TimeSpan.FromMinutes(options.Value.SuccessCacheMinutes));
            return result;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("NBU request timed out.");
            return new(ExchangeRateStatus.Unavailable);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or IOException or NotSupportedException)
        {
            logger.LogWarning("NBU response could not be read ({ErrorType}).", ex.GetType().Name);
            return new(ExchangeRateStatus.Unavailable);
        }
    }

    private sealed record NbuRow(
        [property: JsonPropertyName("cc")] string? Currency,
        [property: JsonPropertyName("rate")] decimal? Rate,
        [property: JsonPropertyName("exchangedate")] string? Date);
}
