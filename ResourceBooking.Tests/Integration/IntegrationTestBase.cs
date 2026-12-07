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

    public Task InitializeAsync() => Factory.ResetAsync();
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
