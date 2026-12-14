namespace iM.SSO.Api.Common.Queryable;

public sealed class QueryResult<T>
{
    public IReadOnlyList<T> Items { get; init; } = [];
    public int TotalItems { get; init; }
    public int Page { get; init; }
    public int PageSize { get; init; }
}
