using Moq;
using ResourceBooking.Application.DTOs;
using ResourceBooking.Application.Interfaces.Repositories;
using ResourceBooking.Application.Interfaces.Services;
using ResourceBooking.Application.Services;
using ResourceBooking.Domain.Entities;

namespace ResourceBooking.Tests.Unit;

public sealed class GoogleLoginServiceTests
{
    [Fact]
    public async Task NewIdentity_CreatesClientAndHashedPassword_ThenReusesIdentity()
    {
        var repository = new Mock<IAuthRepository>();
        User? saved = null;
        repository.Setup(r => r.FindUserByGoogleIdAsync("subject", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => saved);
        repository.Setup(r => r.FindUserByEmailAsync("new@example.test", It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);
        repository.Setup(r => r.AddUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()))
            .Callback<User, CancellationToken>((u, _) => saved = u)
            .ReturnsAsync(true);
        repository.Setup(r => r.AddRefreshTokenAsync(It.IsAny<RefreshToken>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var jwt = new Mock<IJwtTokenService>();
        jwt.Setup(j => j.Create(It.IsAny<User>(), It.IsAny<string>()))
            .Returns<User, string>((_, refresh) => new TokenResponse("test-jwt", refresh, 900));

        var service = new AuthService(repository.Object, jwt.Object);
        var first = await service.GoogleLoginAsync("subject", "NEW@example.test", "   Google User  ", default);
        Assert.NotNull(first);
        Assert.NotNull(saved);
        Assert.Equal("client", saved!.Role);
        Assert.Equal("Google User", saved.Username);
        Assert.Equal("new@example.test", saved.Email);
        Assert.Equal("subject", saved.GoogleId);
        var hash = saved.PasswordHash;
        Assert.NotNull(hash);
        Assert.Equal(60, hash!.Length);
        saved.Role = "manager";
        var second = await service.GoogleLoginAsync("subject", "changed@example.test", "Different name", default);
        Assert.NotNull(second);
        Assert.NotEqual(first.RefreshToken, second.RefreshToken);
        Assert.Equal("manager", saved.Role);
        Assert.Equal(hash, saved.PasswordHash);
        Assert.Equal("Google User", saved.Username);
        repository.Verify(r => r.AddUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Once);
        repository.Verify(r => r.AddRefreshTokenAsync(It.IsAny<RefreshToken>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task EmailConflict_NeverLinksAccountOrIssuesTokens()
    {
        var repository = new Mock<IAuthRepository>();
        repository.Setup(r => r.FindUserByGoogleIdAsync("subject", default)).ReturnsAsync((User?)null);
        repository.Setup(r => r.FindUserByEmailAsync("existing@example.test", default))
            .ReturnsAsync(new User { Username = "Local", Email = "existing@example.test", Role = "admin" });
        var jwt = new Mock<IJwtTokenService>();
        var service = new AuthService(repository.Object, jwt.Object);

        Assert.Null(await service.GoogleLoginAsync("subject", "existing@example.test", "Google", default));
        repository.Verify(r => r.AddUserAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Never);
        jwt.VerifyNoOtherCalls();
    }
}
