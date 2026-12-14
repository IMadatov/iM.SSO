using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Common.Queryable;

public static class QueryableExtensions
{
    public const int MaxPageSize = 200;

    private static readonly BindingFlags PropertyFlags =
        BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase;

    /// <summary>
    /// Applies PrimeNG-style filters while staying on <see cref="IQueryable{T}"/>.
    /// Unknown field, matchMode, or failed value conversion skips that entry.
    /// </summary>
    public static IQueryable<T> ApplyFilters<T>(
        this IQueryable<T> query,
        IReadOnlyDictionary<string, FilterMetadata>? filters)
    {
        if (filters is null || filters.Count == 0)
        {
            return query;
        }

        foreach (var (field, meta) in filters)
        {
            if (string.IsNullOrWhiteSpace(field) || meta is null)
            {
                continue;
            }

            var predicate = TryBuildPredicate<T>(field, meta);
            if (predicate is not null)
            {
                query = query.Where(predicate);
            }
        }

        return query;
    }

    public static IQueryable<T> ApplyFilters<T>(this IQueryable<T> query, QueryRequest request) =>
        query.ApplyFilters(request.Filters);

    /// <summary>
    /// Applies sort while staying on <see cref="IQueryable{T}"/> (translated by EF when possible).
    /// Unknown or empty <paramref name="sortBy"/> leaves the query unchanged.
    /// </summary>
    public static IQueryable<T> ApplySort<T>(this IQueryable<T> query, string? sortBy, bool descending)
    {
        if (string.IsNullOrWhiteSpace(sortBy))
        {
            return query;
        }

        var property = typeof(T).GetProperty(sortBy, PropertyFlags);
        if (property is null)
        {
            return query;
        }

        var parameter = Expression.Parameter(typeof(T), "x");
        var propertyAccess = Expression.Property(parameter, property);
        var lambda = Expression.Lambda(propertyAccess, parameter);

        var methodName = descending ? "OrderByDescending" : "OrderBy";
        var call = Expression.Call(
            typeof(System.Linq.Queryable),
            methodName,
            [typeof(T), property.PropertyType],
            query.Expression,
            Expression.Quote(lambda));

        return query.Provider.CreateQuery<T>(call);
    }

    public static IQueryable<T> ApplySort<T>(this IQueryable<T> query, QueryRequest request) =>
        query.ApplySort(request.SortBy, request.SortDescending);

    /// <summary>
    /// Counts, then pages the queryable. Call after projecting with <c>Select</c> so SQL stays lean.
    /// </summary>
    public static async Task<QueryResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> query,
        QueryRequest request,
        CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize <= 0 ? 20 : request.PageSize, 1, MaxPageSize);

        var totalItems = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new QueryResult<T>
        {
            Items = items,
            TotalItems = totalItems,
            Page = page,
            PageSize = pageSize,
        };
    }

    /// <summary>
    /// Filter → sort → project → page.
    /// </summary>
    public static async Task<QueryResult<TResult>> ToPagedResultAsync<TSource, TResult>(
        this IQueryable<TSource> query,
        QueryRequest request,
        Expression<Func<TSource, TResult>> selector,
        CancellationToken cancellationToken = default)
    {
        query = query.ApplyFilters(request).ApplySort(request);
        var projected = query.Select(selector);
        return await projected.ToPagedResultAsync(request, cancellationToken);
    }

    private static Expression<Func<T, bool>>? TryBuildPredicate<T>(string field, FilterMetadata meta)
    {
        var property = typeof(T).GetProperty(field, PropertyFlags);
        if (property is null)
        {
            return null;
        }

        var parameter = Expression.Parameter(typeof(T), "x");
        var left = Expression.Property(parameter, property);

        try
        {
            Expression? body = meta.MatchMode switch
            {
                FilterMatchMode.IsNull => BuildNullCheck(left, isNull: true),
                FilterMatchMode.IsNotNull => BuildNullCheck(left, isNull: false),
                FilterMatchMode.Equals => BuildComparison(left, property.PropertyType, meta.Value, Expression.Equal),
                FilterMatchMode.NotEquals => BuildComparison(left, property.PropertyType, meta.Value, Expression.NotEqual),
                FilterMatchMode.Gt => BuildComparison(left, property.PropertyType, meta.Value, Expression.GreaterThan),
                FilterMatchMode.Gte => BuildComparison(left, property.PropertyType, meta.Value, Expression.GreaterThanOrEqual),
                FilterMatchMode.Lt => BuildComparison(left, property.PropertyType, meta.Value, Expression.LessThan),
                FilterMatchMode.Lte => BuildComparison(left, property.PropertyType, meta.Value, Expression.LessThanOrEqual),
                FilterMatchMode.Contains => BuildStringCall(left, property.PropertyType, meta.Value, nameof(string.Contains)),
                FilterMatchMode.StartsWith => BuildStringCall(left, property.PropertyType, meta.Value, nameof(string.StartsWith)),
                FilterMatchMode.EndsWith => BuildStringCall(left, property.PropertyType, meta.Value, nameof(string.EndsWith)),
                _ => null,
            };

            return body is null ? null : Expression.Lambda<Func<T, bool>>(body, parameter);
        }
        catch
        {
            return null;
        }
    }

    private static Expression BuildNullCheck(MemberExpression left, bool isNull)
    {
        if (left.Type.IsValueType && Nullable.GetUnderlyingType(left.Type) is null)
        {
            // Non-nullable value type can never be null.
            return Expression.Constant(!isNull);
        }

        var nullConstant = Expression.Constant(null, left.Type);
        return isNull
            ? Expression.Equal(left, nullConstant)
            : Expression.NotEqual(left, nullConstant);
    }

    private static Expression? BuildStringCall(
        MemberExpression left,
        Type propertyType,
        string? rawValue,
        string methodName)
    {
        if (propertyType != typeof(string) || rawValue is null)
        {
            return null;
        }

        var method = typeof(string).GetMethod(methodName, [typeof(string)]);
        if (method is null)
        {
            return null;
        }

        return Expression.Call(left, method, Expression.Constant(rawValue, typeof(string)));
    }

    private static Expression? BuildComparison(
        MemberExpression left,
        Type propertyType,
        string? rawValue,
        Func<Expression, Expression, BinaryExpression> comparison)
    {
        if (rawValue is null)
        {
            return null;
        }

        if (!TryConvertValue(rawValue, propertyType, out var converted))
        {
            return null;
        }

        var right = Expression.Constant(converted, propertyType);
        return comparison(left, right);
    }

    private static bool TryConvertValue(string raw, Type targetType, out object? value)
    {
        value = null;
        var underlying = Nullable.GetUnderlyingType(targetType) ?? targetType;

        try
        {
            if (underlying == typeof(string))
            {
                value = raw;
                return true;
            }

            if (underlying == typeof(Guid))
            {
                if (!Guid.TryParse(raw, out var guid))
                {
                    return false;
                }

                value = guid;
                return true;
            }

            if (underlying == typeof(DateTimeOffset))
            {
                if (!DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dto))
                {
                    return false;
                }

                value = dto;
                return true;
            }

            if (underlying == typeof(DateTime))
            {
                if (!DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dt))
                {
                    return false;
                }

                value = dt;
                return true;
            }

            if (underlying.IsEnum)
            {
                if (Enum.TryParse(underlying, raw, ignoreCase: true, out var enumValue))
                {
                    value = enumValue;
                    return true;
                }

                return false;
            }

            value = Convert.ChangeType(raw, underlying, CultureInfo.InvariantCulture);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
