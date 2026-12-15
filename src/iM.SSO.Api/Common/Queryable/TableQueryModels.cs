using System.Text.Json;

namespace iM.SSO.Api.Common.Queryable;

/// <summary>FE grid body: PrimeNG-style first/rows + filters.</summary>
public sealed class TableQueryRequest
{
    public int? First { get; init; }
    public int? Rows { get; init; }
    public string? SortField { get; init; }
    public int? SortOrder { get; init; }
    public Dictionary<string, TableFilterValue>? Filters { get; init; }
    public string? GlobalFilter { get; init; }

    public QueryRequest ToQueryRequest()
    {
        var pageSize = Math.Clamp(Rows is > 0 ? Rows.Value : 20, 1, QueryableExtensions.MaxPageSize);
        var first = Math.Max(0, First ?? 0);
        var page = (first / pageSize) + 1;

        Dictionary<string, FilterMetadata>? filters = null;
        if (Filters is { Count: > 0 })
        {
            filters = new Dictionary<string, FilterMetadata>(StringComparer.OrdinalIgnoreCase);
            foreach (var (key, value) in Filters)
            {
                filters[key] = value.ToFilterMetadata();
            }
        }

        return new QueryRequest
        {
            Page = page,
            PageSize = pageSize,
            SortBy = SortField,
            SortDescending = SortOrder is -1,
            Search = string.IsNullOrWhiteSpace(GlobalFilter) ? null : GlobalFilter.Trim(),
            Filters = filters,
        };
    }
}

public sealed class TableFilterValue
{
    public JsonElement? Value { get; init; }
    public string? MatchMode { get; init; }

    public FilterMetadata ToFilterMetadata()
    {
        var mode = FilterMatchMode.Equals;
        if (!string.IsNullOrWhiteSpace(MatchMode)
            && Enum.TryParse<FilterMatchMode>(MatchMode, ignoreCase: true, out var parsed))
        {
            mode = parsed;
        }

        string? raw = null;
        if (Value is { } element && element.ValueKind is not JsonValueKind.Null and not JsonValueKind.Undefined)
        {
            raw = element.ValueKind switch
            {
                JsonValueKind.String => element.GetString(),
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                JsonValueKind.Number => element.GetRawText(),
                _ => element.GetRawText(),
            };
        }

        return new FilterMetadata { Value = raw, MatchMode = mode };
    }
}

public sealed class TableQueryResponse<T>
{
    public int Count { get; init; }
    public IReadOnlyList<T> Data { get; init; } = [];

    public static TableQueryResponse<T> From(QueryResult<T> result) =>
        new() { Count = result.TotalItems, Data = result.Items };
}
