namespace ResourceBooking.Api.Files;

public sealed class PhotoStorageOptions
{
    public string UploadPath { get; set; } = "uploads/resources";
    public int MaxFileSizeMb { get; set; } = 5;
    public long MaxFileSizeBytes => MaxFileSizeMb * 1024L * 1024L;

    public static bool IsSafeRelativePath(string path) =>
        !string.IsNullOrWhiteSpace(path) && !Path.IsPathRooted(path) &&
        path.Split('/', '\\').All(part => part.Length > 0 && part != "." && part != ".." &&
            part.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'));
}
