namespace FashionShop.Application.Interfaces;

public interface ICacheService
{
    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default);
    Task SetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken cancellationToken = default);
    Task RemoveAsync(string key, CancellationToken cancellationToken = default);
    Task<long> GetVersionAsync(string namespaceKey, CancellationToken cancellationToken = default);
    Task<long> BumpVersionAsync(string namespaceKey, CancellationToken cancellationToken = default);
}
