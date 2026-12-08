namespace ResourceBooking.Infrastructure.Integrations;

public sealed class ExchangeRateOptions
{
    public string BaseUrl { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; } = 5;
    public int SuccessCacheMinutes { get; set; } = 30;
    public int NegativeCacheMinutes { get; set; } = 5;

    public static bool IsValid(ExchangeRateOptions o) =>
        Uri.TryCreate(o.BaseUrl, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps &&
        o.BaseUrl.EndsWith('/') && string.IsNullOrEmpty(uri.UserInfo) && string.IsNullOrEmpty(uri.Query) &&
        o.TimeoutSeconds is >= 1 and <= 30 && o.SuccessCacheMinutes is >= 1 and <= 1440 &&
        o.NegativeCacheMinutes is >= 1 and <= 60;
}
