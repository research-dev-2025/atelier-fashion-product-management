using FashionShop.Application.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace FashionShop.Infrastructure.Storage;

public sealed class LocalFileStorageService(
    IConfiguration configuration,
    ILogger<LocalFileStorageService> logger) : IFileStorageService
{
    private readonly string _rootPath = Path.GetFullPath(
        configuration["Storage:UploadPath"] ?? Path.Combine(Directory.GetCurrentDirectory(), "uploads"));

    public async Task<StoredFileResult> SaveProductImageAsync(
        Guid productId,
        Stream content,
        string extension,
        CancellationToken cancellationToken = default)
    {
        var safeExt = extension.StartsWith('.') ? extension.ToLowerInvariant() : "." + extension.ToLowerInvariant();
        var storedFileName = $"{Guid.NewGuid():N}{safeExt}";
        var productDir = Path.Combine(_rootPath, "products", productId.ToString("N"));
        Directory.CreateDirectory(productDir);

        var fullPath = Path.Combine(productDir, storedFileName);
        await using (var fs = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
        {
            await content.CopyToAsync(fs, cancellationToken);
        }

        var fileInfo = new FileInfo(fullPath);
        var relativeUrl = $"/uploads/products/{productId:N}/{storedFileName}";
        return new StoredFileResult(relativeUrl, storedFileName, fileInfo.Length);
    }

    public Task DeleteAsync(string relativeUrl, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(relativeUrl) || !relativeUrl.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase))
            return Task.CompletedTask;

        try
        {
            var trimmed = relativeUrl["/uploads/".Length..].Replace('/', Path.DirectorySeparatorChar);
            var candidatePath = Path.GetFullPath(Path.Combine(_rootPath, trimmed));

            // Guard against path traversal outside upload root
            if (!candidatePath.StartsWith(_rootPath, StringComparison.OrdinalIgnoreCase))
            {
                logger.LogWarning("Blocked unsafe file delete path attempt: {RelativeUrl}", relativeUrl);
                return Task.CompletedTask;
            }

            if (File.Exists(candidatePath))
                File.Delete(candidatePath);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to delete stored file {RelativeUrl}", relativeUrl);
        }

        return Task.CompletedTask;
    }
}
