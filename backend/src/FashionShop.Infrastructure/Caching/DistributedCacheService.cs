using System.Text.Json;
using FashionShop.Application.Interfaces;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace FashionShop.Infrastructure.Caching;

public sealed class DistributedCacheService(
    IDistributedCache cache,
    ILogger<DistributedCacheService> logger) : ICacheService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        try
        {
            var raw = await cache.GetStringAsync(key, cancellationToken);
            if (string.IsNullOrEmpty(raw))
                return default;

            return JsonSerializer.Deserialize<T>(raw, JsonOptions);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Cache read failed for key {CacheKey}; degrading gracefully to database.", key);
            return default;
        }
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken cancellationToken = default)
    {
        try
        {
            var serialized = JsonSerializer.Serialize(value, JsonOptions);
            var options = new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = ttl };
            await cache.SetStringAsync(key, serialized, options, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Cache write failed for key {CacheKey}.", key);
        }
    }

    public async Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        try
        {
            await cache.RemoveAsync(key, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Cache remove failed for key {CacheKey}.", key);
        }
    }

    public async Task<long> GetVersionAsync(string namespaceKey, CancellationToken cancellationToken = default)
    {
        var versionKey = VersionKey(namespaceKey);
        try
        {
            var raw = await cache.GetStringAsync(versionKey, cancellationToken);
            return long.TryParse(raw, out var version) ? version : 1L;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Cache version read failed for namespace {Namespace}.", namespaceKey);
            return 1L;
        }
    }

    public async Task<long> BumpVersionAsync(string namespaceKey, CancellationToken cancellationToken = default)
    {
        var versionKey = VersionKey(namespaceKey);
        try
        {
            var current = await GetVersionAsync(namespaceKey, cancellationToken);
            var next = current + 1;
            await cache.SetStringAsync(
                versionKey,
                next.ToString(),
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromDays(7) },
                cancellationToken);
            return next;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Cache version bump failed for namespace {Namespace}.", namespaceKey);
            return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        }
    }

    private static string VersionKey(string namespaceKey) => $"cache-version:{namespaceKey}";
}
