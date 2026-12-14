using ResourceBooking.Application.DTOs;
using ResourceBooking.Domain.Entities;

namespace ResourceBooking.Application.Interfaces.Services;

public interface IJwtTokenService
{
    TokenResponse Create(User user, string refreshToken);
}
