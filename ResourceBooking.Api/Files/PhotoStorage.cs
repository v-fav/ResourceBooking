using Microsoft.Extensions.Options;

namespace ResourceBooking.Api.Files;

public sealed class PhotoStorage(IWebHostEnvironment environment, IOptions<PhotoStorageOptions> options)
{
    private string Root => Path.Combine(environment.ContentRootPath, options.Value.UploadPath);

    public async Task<string> SaveAsync(Stream input, string extension, CancellationToken ct)
    {
        if (extension is not (".png" or ".jpg")) throw new ArgumentException("Unsupported extension.");
        Directory.CreateDirectory(Root);
        var name = Guid.NewGuid().ToString("N") + extension;
        var path = GetPath(name);
        try
        {
            await using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            await input.CopyToAsync(output, ct);
            return name;
        }
        catch
        {
            File.Delete(path);
            throw;
        }
    }

    public (Stream Content, string ContentType)? Open(string? name)
    {
        if (name is null) return null;
        var path = GetPath(name);
        try
        {
            return (File.OpenRead(path), name.EndsWith(".png", StringComparison.Ordinal) ? "image/png" : "image/jpeg");
        }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }

    public void Delete(string? name)
    {
        if (name is not null && Directory.Exists(Root)) File.Delete(GetPath(name));
    }

    private string GetPath(string name)
    {
        if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(name), "N", out _) ||
            Path.GetFileName(name) != name || Path.GetExtension(name) is not (".png" or ".jpg"))
            throw new ArgumentException("Invalid stored filename.");
        return Path.Combine(Root, name);
    }
}
