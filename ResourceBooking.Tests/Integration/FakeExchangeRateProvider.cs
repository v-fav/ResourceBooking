using ResourceBooking.Application.Interfaces.Integrations;

namespace ResourceBooking.Tests.Integration;

public sealed class FakeExchangeRateProvider : IExchangeRateProvider
{
    public Task<ExchangeRateResult> GetRateAsync(string currency, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(currency switch
        {
            "USD" => new ExchangeRateResult(ExchangeRateStatus.Success, 40m, new DateOnly(2026, 12, 7)),
            "UAH" => new ExchangeRateResult(ExchangeRateStatus.Success, 1m),
            "ZZZ" => new ExchangeRateResult(ExchangeRateStatus.NotFound),
            _ => new ExchangeRateResult(ExchangeRateStatus.Unavailable)
        });
    }
}
