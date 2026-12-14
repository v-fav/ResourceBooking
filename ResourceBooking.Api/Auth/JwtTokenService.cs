using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using ResourceBooking.Application.DTOs;
using ResourceBooking.Application.Interfaces.Services;
using ResourceBooking.Domain.Entities;

namespace ResourceBooking.Api.Auth;

public sealed class JwtTokenService(IOptions<JwtOptions> options) : IJwtTokenService
{
    public TokenResponse Create(User user, string refreshToken)
    {
        var settings = options.Value;
        var now = DateTime.UtcNow;
        var claims = new[]
        {
            new Claim("sub", user.Id.ToString(CultureInfo.InvariantCulture)),
            new Claim("email", user.Email),
            new Claim("role", user.Role),
            new Claim("jti", Guid.NewGuid().ToString("N"))
        };
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.Secret));
        var jwt = new JwtSecurityToken(issuer: settings.Issuer, claims: claims,
            notBefore: now, expires: now.AddMinutes(settings.ExpiryMinutes),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new TokenResponse(new JwtSecurityTokenHandler().WriteToken(jwt), refreshToken,
            settings.ExpiryMinutes * 60);
    }
}
