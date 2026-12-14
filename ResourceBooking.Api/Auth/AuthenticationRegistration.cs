using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using ResourceBooking.Application.Interfaces.Repositories;
using ResourceBooking.Application.Interfaces.Services;
using ResourceBooking.Application.Services;
using ResourceBooking.Infrastructure.Repositories;

namespace ResourceBooking.Api.Auth;

public static class AuthenticationRegistration
{
    public static IServiceCollection AddProjectAuthentication(this IServiceCollection services)
    {
        services.AddOptions<JwtOptions>().BindConfiguration("Jwt")
            .Validate(o => !string.IsNullOrWhiteSpace(o.Secret) && Encoding.UTF8.GetByteCount(o.Secret) >= 32,
                "Jwt:Secret must contain at least 32 UTF-8 bytes.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.Issuer), "Jwt:Issuer is required.")
            .Validate(o => o.ExpiryMinutes is > 0 and <= 60, "Jwt:ExpiryMinutes must be between 1 and 60.")
            .ValidateOnStart();
        services.AddSingleton<IJwtTokenService, JwtTokenService>();
        services.AddScoped<IAuthRepository, AuthRepository>();
        services.AddScoped<AuthService>();
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                bearer.MapInboundClaims = false;
                bearer.IncludeErrorDetails = false;
                bearer.Events = new JwtBearerEvents
                {
                    OnTokenValidated = async context =>
                    {
                        var principal = context.Principal!;
                        var role = principal.FindFirst("role")?.Value;
                        if (!int.TryParse(principal.FindFirst("sub")?.Value, out var id) || id <= 0 ||
                            role is not (AccessRules.Admin or AccessRules.Manager or AccessRules.Client))
                        {
                            context.Fail("Invalid user claims.");
                            return;
                        }
                        var repository = context.HttpContext.RequestServices.GetRequiredService<IUserRepository>();
                        var user = await repository.GetByIdAsync(id, context.HttpContext.RequestAborted);
                        if (user is null || user.Role != role || user.PasswordHash is null)
                            context.Fail("Account or role has changed.");
                    }
                };
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true, ValidIssuer = jwt.Value.Issuer,
                    ValidateAudience = false,
                    ValidateLifetime = true, RequireExpirationTime = true,
                    RequireSignedTokens = true, ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Value.Secret)),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256], ClockSkew = TimeSpan.Zero,
                    NameClaimType = "sub", RoleClaimType = "role"
                };
            });
        return services;
    }
}
