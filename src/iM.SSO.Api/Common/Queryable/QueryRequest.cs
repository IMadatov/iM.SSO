namespace iM.SSO.Api.Common.Queryable;

public sealed class QueryRequest
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public string? SortBy { get; init; }
    public bool SortDescending { get; init; }
    public string? Search { get; init; }

    /// <summary>
    /// PrimeNG-style filters: property name → { value, matchMode }. Combined with AND.
    /// </summary>
    public IReadOnlyDictionary<string, FilterMetadata>? Filters { get; init; }
}
