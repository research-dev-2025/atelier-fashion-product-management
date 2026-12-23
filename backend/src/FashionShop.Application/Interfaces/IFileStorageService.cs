namespace FashionShop.Application.Interfaces;

public sealed record StoredFileResult(string RelativeUrl, string StoredFileName, long SizeBytes);

public interface IFileStorageService
{
    Task<StoredFileResult> SaveProductImageAsync(
        Guid productId,
        Stream content,
        string extension,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(string relativeUrl, CancellationToken cancellationToken = default);
}
