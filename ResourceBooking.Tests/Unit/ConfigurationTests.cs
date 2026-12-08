using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using ResourceBooking.Api.Configuration;

namespace ResourceBooking.Tests.Unit;

public sealed class ConfigurationTests
{
    private static IHost Build(string connection, string title, string version, string? titleOverride = null)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = connection,
            ["OpenApi:Title"] = title,
            ["OpenApi:Version"] = version
        });
        if (titleOverride is not null)
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["OpenApi:Title"] = titleOverride });
        builder.Services.AddProjectOptions();
        return builder.Build();
    }

    [Theory]
    [InlineData("", "ResourceBooking", "v1")]
    [InlineData("Server=localhost;Database=test", "", "v1")]
    [InlineData("Server=localhost;Database=test", "ResourceBooking", "")]
    public async Task InvalidSettings_StopHostBeforeRequests(string connection, string title, string version)
    {
        using var host = Build(connection, title, version);
        await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync());
    }

    [Fact]
    public async Task ValidSettings_AndHigherPriorityOverride_StartHost()
    {
        using var host = Build("Server=localhost;Database=test", "ResourceBooking", "v1", "Overridden title");
        await host.StartAsync();
        Assert.Equal("Overridden title", host.Services.GetRequiredService<IOptions<OpenApiOptions>>().Value.Title);
        Assert.Equal("Server=localhost;Database=test", host.Services.GetRequiredService<IOptions<DatabaseOptions>>().Value.DefaultConnection);
        await host.StopAsync();
    }
}
