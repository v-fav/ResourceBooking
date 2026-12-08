namespace ResourceBooking.Application.Interfaces.Integrations;

public enum ExchangeRateStatus { Success, NotFound, Unavailable }

public sealed record ExchangeRateResult(ExchangeRateStatus Status, decimal? Rate = null, DateOnly? Date = null);

public interface IExchangeRateProvider
{
    Task<ExchangeRateResult> GetRateAsync(string currency, CancellationToken cancellationToken = default);
}
