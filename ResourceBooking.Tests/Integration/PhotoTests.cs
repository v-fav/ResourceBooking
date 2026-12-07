using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using ResourceBooking.Application.DTOs;

namespace ResourceBooking.Tests.Integration;

[Collection(IntegrationTestCollection.Name)]
public sealed class PhotoTests(ResourceBookingWebApplicationFactory factory) : IntegrationTestBase(factory)
{
    private static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+a4KsAAAAASUVORK5CYII=");
    private string[] Files() => Directory.Exists(Factory.UploadPath) ? Directory.GetFiles(Factory.UploadPath) : [];
    private Task<string?> StoredName(int id) => InDb(db => db.Resources.Where(r => r.Id == id).Select(r => r.PhotoFileName).SingleAsync());

    private async Task<HttpResponseMessage> Upload(int id, byte[] bytes, string name = "image.png", string mime = "image/png")
    {
        using var form = new MultipartFormDataContent();
        using var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue(mime);
        form.Add(content, "photo", name);
        return await Client.PostAsync($"/api/resources/{id}/photo", form);
    }

    [Fact]
    public async Task UploadDownloadReplaceDelete_ChecksHttpDatabaseAndDisk()
    {
        var seed = await SeedAsync();
        var url = $"/api/resources/{seed.ResourceId}/photo";
        var response = await Upload(seed.ResourceId, Png, "original.png");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(url, (await response.Content.ReadFromJsonAsync<ResourceResponseDto>())!.PhotoUrl);
        var oldName = (await StoredName(seed.ResourceId))!;
        Assert.NotEqual("original.png", oldName);
        Assert.True(File.Exists(Path.Combine(Factory.UploadPath, oldName)));
        Assert.Equal(Png, await File.ReadAllBytesAsync(Assert.Single(Files())));
        var downloaded = await Client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, downloaded.StatusCode);
        Assert.Equal("image/png", downloaded.Content.Headers.ContentType!.MediaType);
        Assert.Equal(Png, await downloaded.Content.ReadAsByteArrayAsync());
        Assert.Equal(HttpStatusCode.OK, (await Upload(seed.ResourceId, Png, "replacement.png")).StatusCode);
        Assert.NotEqual(oldName, await StoredName(seed.ResourceId));
        Assert.False(File.Exists(Path.Combine(Factory.UploadPath, oldName)));
        Assert.Single(Files());
        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync(url)).StatusCode);
        Assert.Null(await StoredName(seed.ResourceId));
        Assert.Empty(Files());
        Assert.Null((await Client.GetFromJsonAsync<ResourceResponseDto>($"/api/resources/{seed.ResourceId}"))!.PhotoUrl);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync(url)).StatusCode);
    }

    [Theory]
    [InlineData("empty")]
    [InlineData("large")]
    [InlineData("wrong-extension")]
    [InlineData("wrong-mime")]
    [InlineData("fake-png")]
    public async Task InvalidImage_DoesNotWriteFile(string mode)
    {
        var seed = await SeedAsync();
        byte[] bytes = mode switch { "empty" => [], "large" => new byte[5 * 1024 * 1024 + 1], "fake-png" => new byte[12], _ => Png };
        var response = await Upload(seed.ResourceId, bytes, mode == "wrong-extension" ? "file.txt" : "file.png", mode == "wrong-mime" ? "text/plain" : "image/png");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(Files());
        Assert.Null(await StoredName(seed.ResourceId));
    }

    [Fact]
    public async Task UnknownResource_Returns404_NoFileWritten()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await Upload(int.MaxValue, Png)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync("/api/resources/2147483647/photo")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.DeleteAsync("/api/resources/2147483647/photo")).StatusCode);
        Assert.Empty(Files());
    }

    [Fact]
    public async Task DeleteResource_RemovesPhoto()
    {
        var seed = await SeedAsync();
        Assert.Equal(HttpStatusCode.OK, (await Upload(seed.ResourceId, Png)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Client.DeleteAsync($"/api/resources/{seed.ResourceId}")).StatusCode);
        Assert.Empty(Files());
        Assert.False(await InDb(db => db.Resources.AnyAsync(r => r.Id == seed.ResourceId)));
    }
}
