using iM.SSO.Api.Common.Queryable;

namespace iM.SSO.Api.Tests;

public sealed class QueryableExtensionsTests
{
    private sealed record Item(int Id, string Name, bool Active, int? Score);

    private static IQueryable<Item> Sample() => new[]
    {
        new Item(1, "admin", true, 10),
        new Item(2, "guest", false, null),
        new Item(3, "administrator", true, 20),
    }.AsQueryable();

    [Fact]
    public void ApplySort_orders_by_property_name()
    {
        var sorted = Sample().ApplySort("Name", descending: false).ToList();

        Assert.Equal(["admin", "administrator", "guest"], sorted.Select(x => x.Name));
    }

    [Fact]
    public void ApplySort_ignores_unknown_property()
    {
        var data = new[] { new Item(2, "b", false, null), new Item(1, "a", true, 1) }.AsQueryable();

        var sorted = data.ApplySort("Nope", descending: true).ToList();

        Assert.Equal(2, sorted[0].Id);
        Assert.Equal(1, sorted[1].Id);
    }

    [Fact]
    public void ApplyFilters_contains_on_string()
    {
        var filters = new Dictionary<string, FilterMetadata>(StringComparer.OrdinalIgnoreCase)
        {
            ["name"] = new FilterMetadata { Value = "admin", MatchMode = FilterMatchMode.Contains },
        };

        var result = Sample().ApplyFilters(filters).ToList();

        Assert.Equal(2, result.Count);
        Assert.All(result, x => Assert.Contains("admin", x.Name, StringComparison.Ordinal));
    }

    [Fact]
    public void ApplyFilters_equals_bool()
    {
        var filters = new Dictionary<string, FilterMetadata>
        {
            ["Active"] = new FilterMetadata { Value = "true", MatchMode = FilterMatchMode.Equals },
        };

        var result = Sample().ApplyFilters(filters).ToList();

        Assert.Equal(2, result.Count);
        Assert.All(result, x => Assert.True(x.Active));
    }

    [Fact]
    public void ApplyFilters_ands_multiple_rules()
    {
        var request = new QueryRequest
        {
            Filters = new Dictionary<string, FilterMetadata>
            {
                ["Name"] = new FilterMetadata { Value = "admin", MatchMode = FilterMatchMode.Contains },
                ["Active"] = new FilterMetadata { Value = "true", MatchMode = FilterMatchMode.Equals },
            },
        };

        var result = Sample().ApplyFilters(request).ToList();

        Assert.Equal(2, result.Count);
    }

    [Fact]
    public void ApplyFilters_ignores_unknown_field()
    {
        var filters = new Dictionary<string, FilterMetadata>
        {
            ["Nope"] = new FilterMetadata { Value = "x", MatchMode = FilterMatchMode.Equals },
        };

        var result = Sample().ApplyFilters(filters).ToList();

        Assert.Equal(3, result.Count);
    }

    [Fact]
    public void ApplyFilters_isNull_on_nullable()
    {
        var filters = new Dictionary<string, FilterMetadata>
        {
            ["Score"] = new FilterMetadata { MatchMode = FilterMatchMode.IsNull },
        };

        var result = Sample().ApplyFilters(filters).ToList();

        Assert.Single(result);
        Assert.Equal(2, result[0].Id);
        Assert.Null(result[0].Score);
    }

    [Fact]
    public void ApplyFilters_gte_on_int()
    {
        var filters = new Dictionary<string, FilterMetadata>
        {
            ["Id"] = new FilterMetadata { Value = "2", MatchMode = FilterMatchMode.Gte },
        };

        var result = Sample().ApplyFilters(filters).Select(x => x.Id).ToList();

        Assert.Equal([2, 3], result);
    }
}
