using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Hosting;

namespace iM.SSO.Infrastructure.Caching;

public sealed class CacheManager(HybridCache cache, IHostEnvironment hostEnvironment) : ICacheManager
{
    public const string AppPrefix = "iM.SSO";

    public string Environment { get; } = NormalizeSegment(hostEnvironment.EnvironmentName, nameof(hostEnvironment.EnvironmentName));

    public string EnvironmentTag => $"{AppPrefix}:{Environment}";

    public string BuildKey(string module, string entity, string identifier)
    {
        var m = NormalizeSegment(module, nameof(module));
        var e = NormalizeSegment(entity, nameof(entity));
        var id = NormalizeSegment(identifier, nameof(identifier));
        return $"{AppPrefix}:{Environment}:{m}:{e}:{id}";
    }

    public string ModuleTag(string module)
    {
        var m = NormalizeSegment(module, nameof(module));
        return $"{AppPrefix}:{Environment}:{m}";
    }

    public string EntityTag(string module, string entity)
    {
        var m = NormalizeSegment(module, nameof(module));
        var e = NormalizeSegment(entity, nameof(entity));
        return $"{AppPrefix}:{Environment}:{m}:{e}";
    }

    public ValueTask<T> GetOrCreateAsync<T>(
        string module,
        string entity,
        string identifier,
        Func<CancellationToken, ValueTask<T>> factory,
        HybridCacheEntryOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(factory);

        var key = BuildKey(module, entity, identifier);
        var tags = new[]
        {
            EnvironmentTag,
            ModuleTag(module),
            EntityTag(module, entity),
        };

        return cache.GetOrCreateAsync(
            key,
            factory,
            options,
            tags,
            cancellationToken);
    }

    public ValueTask RemoveAsync(
        string module,
        string entity,
        string identifier,
        CancellationToken cancellationToken = default) =>
        cache.RemoveAsync(BuildKey(module, entity, identifier), cancellationToken);

    public ValueTask InvalidateModuleAsync(string module, CancellationToken cancellationToken = default) =>
        cache.RemoveByTagAsync(ModuleTag(module), cancellationToken);

    public ValueTask InvalidateEntityAsync(
        string module,
        string entity,
        CancellationToken cancellationToken = default) =>
        cache.RemoveByTagAsync(EntityTag(module, entity), cancellationToken);

    public ValueTask InvalidateEnvironmentAsync(CancellationToken cancellationToken = default) =>
        cache.RemoveByTagAsync(EnvironmentTag, cancellationToken);

    internal static string NormalizeSegment(string value, string paramName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, paramName);

        var normalized = value.Trim().ToLowerInvariant();
        if (normalized.Contains(':', StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"Cache key segment '{paramName}' must not contain ':'.",
                paramName);
        }

        return normalized;
    }
}
