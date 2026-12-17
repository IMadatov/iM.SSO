using Microsoft.Extensions.Caching.Hybrid;

namespace iM.SSO.Infrastructure.Caching;

/// <summary>
/// Shared cache control: keys <c>iM.SSO:{environment}:{module}:{entity}:{identifier}</c>
/// and tag-based invalidation by module / entity / environment.
/// </summary>
public interface ICacheManager
{
    string Environment { get; }

    /// <summary>Builds <c>iM.SSO:{env}:{module}:{entity}:{identifier}</c>.</summary>
    string BuildKey(string module, string entity, string identifier);

    /// <summary>Tag covering all entries for a module in this environment.</summary>
    string ModuleTag(string module);

    /// <summary>Tag covering all entries for a module+entity in this environment.</summary>
    string EntityTag(string module, string entity);

    /// <summary>Tag covering all entries for this environment (<c>iM.SSO:{env}</c>).</summary>
    string EnvironmentTag { get; }

    ValueTask<T> GetOrCreateAsync<T>(
        string module,
        string entity,
        string identifier,
        Func<CancellationToken, ValueTask<T>> factory,
        HybridCacheEntryOptions? options = null,
        CancellationToken cancellationToken = default);

    ValueTask RemoveAsync(
        string module,
        string entity,
        string identifier,
        CancellationToken cancellationToken = default);

    ValueTask InvalidateModuleAsync(string module, CancellationToken cancellationToken = default);

    ValueTask InvalidateEntityAsync(
        string module,
        string entity,
        CancellationToken cancellationToken = default);

    ValueTask InvalidateEnvironmentAsync(CancellationToken cancellationToken = default);
}
