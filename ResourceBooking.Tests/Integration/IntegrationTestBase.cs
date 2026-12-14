using System.Net.Http.Headers;
using Microsoft.EntityFrameworkCore;
using System.Net.Http.Json;
using ResourceBooking.Application.DTOs;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using ResourceBooking.Domain.Entities;
using ResourceBooking.Infrastructure.Persistence;

namespace ResourceBooking.Tests.Integration;

[CollectionDefinition(IntegrationTestCollection.Name)]
public sealed class IntegrationTestCollection : ICollectionFixture<ResourceBookingWebApplicationFactory>
{
    public const string Name = "ResourceBooking integration tests";
}

public abstract class IntegrationTestBase : IAsyncLifetime
{
    protected ResourceBookingWebApplicationFactory Factory { get; }
    protected HttpClient Client { get; }

    protected IntegrationTestBase(ResourceBookingWebApplicationFactory factory)
    {
        Factory = factory;
        Client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false
        });
    }

    protected virtual bool AuthenticateByDefault => true;

    public async Task InitializeAsync()
    {
        await Factory.ResetAsync();
        if (!AuthenticateByDefault) return;
        var email = "integration@example.test";
        var password = "DemoPassword123";
        using var registered = await Client.PostAsJsonAsync("/auth/register", new { username = "Integration", email, password });
        registered.EnsureSuccessStatusCode();
        // The CRUD regression tests exercise the administrator's full access.
        // Role-specific restrictions are covered in Stage6Tests.
        await InDb(db => db.Users.Where(u => u.Email == email)
            .ExecuteUpdateAsync(update => update.SetProperty(u => u.Role, "admin")));
        using var loggedIn = await Client.PostAsJsonAsync("/auth/login", new { email, password });
        loggedIn.EnsureSuccessStatusCode();
        var tokens = (await loggedIn.Content.ReadFromJsonAsync<TokenResponse>())!;
        Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
    }
    public Task DisposeAsync() { Client.Dispose(); return Task.CompletedTask; }

    protected async Task<T> InDb<T>(Func<AppDbContext, Task<T>> action)
    {
        using var scope = Factory.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    protected Task<(int OwnerId, int ClientId, int ResourceId)> SeedAsync() => InDb(async db =>
    {
        var owner = new User { Username = "Owner", Email = "owner@example.test", Role = "manager" };
        var client = new User { Username = "Client", Email = "client@example.test" };
        db.Users.AddRange(owner, client);
        await db.SaveChangesAsync();
        var resource = new Resource { Name = "Meeting room", Type = "Room", HourlyRate = 250, OwnerId = owner.Id };
        db.Resources.Add(resource);
        await db.SaveChangesAsync();
        return (owner.Id, client.Id, resource.Id);
    });
}
