using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ResourceBooking.Infrastructure.Persistence;

namespace ResourceBooking.Api.Files;

public sealed class ResourcePhotoService(AppDbContext db, PhotoStorage storage,
    IOptions<PhotoStorageOptions> options)
{
    private static readonly byte[] PngSignature = [137, 80, 78, 71, 13, 10, 26, 10];

    public async Task<int> UploadAsync(int id, IFormFile? photo, CancellationToken ct)
    {
        var resource = await db.Resources.FindAsync([id], ct);
        if (resource is null) return 404;
        if (photo is null || photo.Length == 0 || photo.Length > options.Value.MaxFileSizeBytes) return 400;
        var extension = Path.GetExtension(photo.FileName).ToLowerInvariant();
        if (extension is not (".png" or ".jpg" or ".jpeg")) return 400;
        await using var stream = photo.OpenReadStream();
        var header = new byte[8];
        if (await stream.ReadAtLeastAsync(header, header.Length, false, ct) < header.Length) return 400;
        var isPng = header.SequenceEqual(PngSignature);
        var isJpeg = header[0] == 0xff && header[1] == 0xd8 && header[2] == 0xff;
        if (extension == ".png" ? !isPng || photo.ContentType != "image/png" : !isJpeg || photo.ContentType != "image/jpeg") return 400;
        stream.Position = 0;
        var oldName = resource.PhotoFileName;
        var newName = await storage.SaveAsync(stream, isPng ? ".png" : ".jpg", ct);
        resource.PhotoFileName = newName;
        resource.PhotoUrl = null;
        try { await db.SaveChangesAsync(ct); }
        catch { storage.Delete(newName); throw; }
        storage.Delete(oldName);
        return 200;
    }

    public async Task<(Stream Content, string ContentType)?> OpenAsync(int id, CancellationToken ct)
    {
        var resource = await db.Resources.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, ct);
        return storage.Open(resource?.PhotoFileName);
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct)
    {
        var resource = await db.Resources.FindAsync([id], ct);
        if (resource is null) return false;
        var name = resource.PhotoFileName;
        resource.PhotoFileName = null;
        resource.PhotoUrl = null;
        await db.SaveChangesAsync(ct);
        storage.Delete(name);
        return true;
    }
}
