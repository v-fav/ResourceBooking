using System.Net;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ResourceBooking.Application.Interfaces.Integrations;
using ResourceBooking.Infrastructure.Integrations;

namespace ResourceBooking.Tests.Unit;

public sealed class ExchangeRateTests
{
    private static NbuExchangeRateProvider Create(HttpClient client, IMemoryCache cache) => new(client, cache,
        Options.Create(new ExchangeRateOptions()), NullLogger<NbuExchangeRateProvider>.Instance);

    private static HttpClient Client(StubHandler handler) => new(handler)
    { BaseAddress = new Uri("https://example.test/NBUStatService/v1/statdirectory/"), Timeout = TimeSpan.FromSeconds(2) };

    private static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) => new(status)
    { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task Success_ParsesRate_EncodesQuery_AndCachesNormalizedCurrency()
    {
        var handler = new StubHandler((_, _) => Task.FromResult(Json("[{\"cc\":\"USD\",\"rate\":40.5,\"exchangedate\":\"07.12.2026\"}]")));
        using var client = Client(handler);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = Create(client, cache);
        var first = await service.GetRateAsync(" usd ");
        Assert.Equal(ExchangeRateStatus.Success, first.Status);
        Assert.Equal(40.5m, first.Rate);
        Assert.Equal(new DateOnly(2026, 12, 7), first.Date);
        Assert.Equal(first, await service.GetRateAsync("USD"));
        Assert.Equal(1, handler.Calls);
        Assert.Equal("?json&valcode=USD", handler.LastUri!.Query);
        Assert.Equal(1m, (await service.GetRateAsync("UAH")).Rate);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task EmptyArray_IsNegativeResult_AndIsCached()
    {
        var handler = new StubHandler((_, _) => Task.FromResult(Json("[]")));
        using var client = Client(handler);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = Create(client, cache);
        Assert.Equal(ExchangeRateStatus.NotFound, (await service.GetRateAsync("ZZZ")).Status);
        Assert.Equal(ExchangeRateStatus.NotFound, (await service.GetRateAsync("ZZZ")).Status);
        Assert.Equal(1, handler.Calls);
    }

    [Theory]
    [InlineData("http")]
    [InlineData("json")]
    [InlineData("invalid-rate")]
    [InlineData("network")]
    [InlineData("timeout")]
    public async Task TemporaryFailure_IsNotCached(string kind)
    {
        var handler = new StubHandler((_, _) => kind switch
        {
            "http" => Task.FromResult(Json("{}", HttpStatusCode.ServiceUnavailable)),
            "json" => Task.FromResult(Json("not-json")),
            "invalid-rate" => Task.FromResult(Json("[{\"cc\":\"EUR\",\"rate\":0}]")),
            "network" => Task.FromException<HttpResponseMessage>(new HttpRequestException("Network failure")),
            _ => Task.FromException<HttpResponseMessage>(new TaskCanceledException("Timeout"))
        });
        using var client = Client(handler);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = Create(client, cache);
        Assert.Equal(ExchangeRateStatus.Unavailable, (await service.GetRateAsync("EUR")).Status);
        Assert.Equal(ExchangeRateStatus.Unavailable, (await service.GetRateAsync("EUR")).Status);
        Assert.Equal(2, handler.Calls);
    }

    [Fact]
    public async Task ClientCancellation_IsPropagated()
    {
        using var cts = new CancellationTokenSource();
        var handler = new StubHandler((_, token) => { cts.Cancel(); return Task.FromCanceled<HttpResponseMessage>(token); });
        using var client = Client(handler);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Create(client, cache).GetRateAsync("EUR", cts.Token));
    }

    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        public Uri? LastUri { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            LastUri = request.RequestUri;
            return send(request, cancellationToken);
        }
    }
}
