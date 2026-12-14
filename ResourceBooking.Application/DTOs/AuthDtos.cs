using System.ComponentModel.DataAnnotations;
using ResourceBooking.Application.Validation;

namespace ResourceBooking.Application.DTOs;

public sealed class RegisterRequest
{
    [Required, MaxLength(100)] public string Username { get; init; } = string.Empty;
    [Required, EmailAddress, MaxLength(255)] public string Email { get; init; } = string.Empty;
    [Required, Password] public string Password { get; init; } = string.Empty;
}

public sealed class LoginRequest
{
    [Required, EmailAddress, MaxLength(255)] public string Email { get; init; } = string.Empty;
    [Required, Password] public string Password { get; init; } = string.Empty;
}

public sealed class RefreshTokenRequest
{
    [Required, MaxLength(256)] public string RefreshToken { get; init; } = string.Empty;
}

public sealed record UserDto(int Id, string Username, string Email, string Role);
public sealed record TokenResponse(string AccessToken, string RefreshToken, int ExpiresIn);
