using System.Net.Mail;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.Extensions.Options;
using ResourceBooking.Application.Services;

namespace ResourceBooking.Api.Auth;

public static class GoogleAuthenticationRegistration
{
    public const string CallbackPath = "/auth/google/callback";

    public static IServiceCollection AddProjectGoogle(this IServiceCollection services)
    {
        services.AddOptions<GoogleSettings>().BindConfiguration("Google")
            .Validate(o => !o.Enabled ||
                (!string.IsNullOrWhiteSpace(o.ClientId) && !string.IsNullOrWhiteSpace(o.ClientSecret)),
                "Google:ClientId and Google:ClientSecret are required when Google:Enabled is true.")
            .ValidateOnStart();

        // Resolve configuration at host startup, including environment and test-host overrides.
        services.AddSingleton<IAuthenticationSchemeProvider, ProjectAuthenticationSchemeProvider>();

        services.AddAuthentication()
            .AddCookie("GoogleExternal")
            .AddGoogle(options =>
            {
                options.SignInScheme = "GoogleExternal";
                options.CallbackPath = CallbackPath;
                options.UsePkce = true;
                options.SaveTokens = false;
                options.BackchannelTimeout = TimeSpan.FromSeconds(15);
                options.Events.OnCreatingTicket = context =>
                {
                    var id = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                    var email = context.Principal?.FindFirstValue(ClaimTypes.Email);
                    if (string.IsNullOrWhiteSpace(id) || id.Length > 255 || id.Any(char.IsControl) ||
                        string.IsNullOrWhiteSpace(email) || email.Length > 255 || email.Any(char.IsControl) ||
                        !MailAddress.TryCreate(email, out var address) || address.Address != email ||
                        !context.User.TryGetProperty("email_verified", out var verified) ||
                        verified.ValueKind != JsonValueKind.True)
                        throw new AuthenticationFailureException("Google profile is incomplete or unverified.");

                    return Task.CompletedTask;
                };
                options.Events.OnTicketReceived = async context =>
                {
                    context.HandleResponse();
                    NoStore(context.Response);
                    var principal = context.Principal!;
                    var auth = context.HttpContext.RequestServices.GetRequiredService<AuthService>();
                    var tokens = await auth.GoogleLoginAsync(
                        principal.FindFirstValue(ClaimTypes.NameIdentifier)!,
                        principal.FindFirstValue(ClaimTypes.Email)!,
                        principal.FindFirstValue(ClaimTypes.Name),
                        context.HttpContext.RequestAborted);
                    if (tokens is null)
                    {
                        await Results.Problem(statusCode: 409, title: "Account already exists",
                            detail: "Sign in using the original method. Automatic account linking is not supported.")
                            .ExecuteAsync(context.HttpContext);
                        return;
                    }
                    // Return local tokens in JSON, never in a redirect URL or cookie.
                    await context.Response.WriteAsJsonAsync(tokens, context.HttpContext.RequestAborted);
                };
                options.Events.OnRemoteFailure = async context =>
                {
                    context.HandleResponse();
                    NoStore(context.Response);
                    await Results.Problem(statusCode: 400, title: "Google sign-in failed",
                        detail: "Restart Google sign-in in the same browser.")
                        .ExecuteAsync(context.HttpContext);
                };
            });

        services.AddOptions<GoogleOptions>(GoogleDefaults.AuthenticationScheme)
            .Configure<IOptions<GoogleSettings>>((options, google) =>
            {
                options.ClientId = google.Value.ClientId;
                options.ClientSecret = google.Value.ClientSecret;
            });

        return services;
    }

    public static void NoStore(HttpResponse response)
    {
        response.Headers.CacheControl = "no-store";
        response.Headers.Pragma = "no-cache";
        response.Headers["Referrer-Policy"] = "no-referrer";
    }
}

public sealed class GoogleSettings
{
    public bool Enabled { get; set; }
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";
}

public sealed class ProjectAuthenticationSchemeProvider : AuthenticationSchemeProvider
{
    public ProjectAuthenticationSchemeProvider(IOptions<AuthenticationOptions> options, IOptions<GoogleSettings> google)
        : base(options)
    {
        if (!google.Value.Enabled)
        {
            RemoveScheme(GoogleDefaults.AuthenticationScheme);
            RemoveScheme("GoogleExternal");
        }
    }
}
