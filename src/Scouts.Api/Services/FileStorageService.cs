namespace Scouts.Api.Services;

public sealed class FileStorageService(IWebHostEnvironment environment, IConfiguration configuration)
{
    private static readonly HashSet<string> ImageExtensions = [".jpg", ".jpeg", ".png", ".webp"];
    private static readonly HashSet<string> DocumentExtensions = [".jpg", ".jpeg", ".png", ".webp", ".pdf"];
    private long MaxBytes => Math.Max(1, configuration.GetValue("Uploads:MaxFileSizeMb", 5)) * 1024L * 1024L;

    public async Task<string> SaveAsync(IFormFile file, string category, bool imageOnly, CancellationToken cancellationToken)
    {
        if (file.Length <= 0 || file.Length > MaxBytes) throw new InvalidOperationException($"File size must be between 1 byte and {MaxBytes / 1024 / 1024} MB.");
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var allowed = imageOnly ? ImageExtensions : DocumentExtensions;
        if (!allowed.Contains(extension)) throw new InvalidOperationException("Unsupported file type.");
        var root = Path.Combine(environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot"), "uploads", category);
        Directory.CreateDirectory(root);
        var name = $"{Guid.NewGuid():N}{extension}";
        var path = Path.Combine(root, name);
        await using var stream = File.Create(path);
        await file.CopyToAsync(stream, cancellationToken);
        return $"/uploads/{category}/{name}";
    }
}
