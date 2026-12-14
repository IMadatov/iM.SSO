namespace iM.SSO.Api.Common.Queryable;

public sealed class FilterMetadata
{
    public string? Value { get; init; }
    public FilterMatchMode MatchMode { get; init; } = FilterMatchMode.Equals;
}
