using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ResourceBooking.Infrastructure.Persistence;
using Testcontainers.MySql;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ResourceBooking.Application.Interfaces.Integrations;

namespace ResourceBooking.Tests.Integration;

public sealed class ResourceBookingWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly MySqlContainer _mysql = new MySqlBuilder()
        .WithImage("mysql:8.0")
        .WithDatabase("resourcebooking_tests")
        .WithUsername("testuser")
        .WithPassword(Guid.NewGuid().ToString("N"))
        .Build();

    private readonly string _jwtSecret = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
    private string? _resolvedUploadPath;
    private readonly string _uploadFolder = "test-uploads-" + Guid.NewGuid().ToString("N");
    public string UploadPath => _resolvedUploadPath ??= Path.Combine(Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath, _uploadFolder);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = _mysql.GetConnectionString(),
            ["Jwt:Secret"] = _jwtSecret,
            ["Google:Enabled"] = "false",
            ["FileStorage:UploadPath"] = _uploadFolder,
            ["FileStorage:MaxFileSizeMb"] = "5",
            ["BookingConfirmation:DelayMilliseconds"] = "0",
            ["BookingConfirmation:SimulateFailure"] = "false"
        }));
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IExchangeRateProvider>();
            services.AddSingleton<IExchangeRateProvider, FakeExchangeRateProvider>();
        });
    }

    public async Task InitializeAsync()
    {
        await _mysql.StartAsync();
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (db.Database.GetDbConnection().Database != "resourcebooking_tests" ||
            scope.ServiceProvider.GetRequiredService<IConfiguration>().GetConnectionString("DefaultConnection") != _mysql.GetConnectionString())
            throw new InvalidOperationException("Refusing to test against a non-container database.");
        await db.Database.MigrateAsync();
    }

    public async Task ResetAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Bookings.ExecuteDeleteAsync();
        await db.Resources.ExecuteDeleteAsync();
        await db.RefreshTokens.ExecuteDeleteAsync();
        await db.Users.ExecuteDeleteAsync();
        if (Directory.Exists(UploadPath)) Directory.Delete(UploadPath, true);
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        try
        {
            if (_resolvedUploadPath is not null && Directory.Exists(_resolvedUploadPath)) Directory.Delete(_resolvedUploadPath, true);
        }
        finally
        {
            await base.DisposeAsync();
            await _mysql.DisposeAsync();
        }
    }
}
