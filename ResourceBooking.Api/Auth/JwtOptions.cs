namespace ResourceBooking.Api.Auth;

public sealed class JwtOptions
{
    public string Secret { get; set; } = string.Empty;
    public string Issuer { get; set; } = "ResourceBooking";
    public int ExpiryMinutes { get; set; } = 15;
}
