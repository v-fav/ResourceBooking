using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ResourceBooking.Api.Auth;

namespace ResourceBooking.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("auth/google")]
public sealed class GoogleAuthController(IAuthenticationSchemeProvider schemes) : ControllerBase
{
    /// <summary>Start Google sign-in in a browser (not Swagger Try it out).</summary>
    [HttpGet("login")]
    [ProducesResponseType(302)]
    [ProducesResponseType(typeof(ProblemDetails), 503)]
    public async Task<IActionResult> Login()
    {
        GoogleAuthenticationRegistration.NoStore(Response);
        if (await schemes.GetSchemeAsync(GoogleDefaults.AuthenticationScheme) is null)
            return Problem(statusCode: 503, title: "Google sign-in is disabled");

        return Challenge(new AuthenticationProperties { RedirectUri = "/" },
            GoogleDefaults.AuthenticationScheme);
    }
}
