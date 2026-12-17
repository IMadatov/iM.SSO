using iM.SSO.Api.Common.Queryable;
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Admins;

public static class AdminMappings
{
    public static AdminResponse ToResponse(User user)
    {
        var roles = user.UserRoles
            .Where(ur => ur.Role is { IsDeleted: false })
            .Select(ur => ur.Role)
            .OrderBy(r => r.Name)
            .ToArray();

        return new AdminResponse(
            user.Id.ToString(),
            user.Email,
            user.DisplayName,
            IsBlocked: !user.IsActive,
            user.LastLoginAt,
            roles.Select(r => r.Id.ToString()).ToArray(),
            roles.Select(r => new RoleSummary(r.Id.ToString(), r.Name)).ToArray(),
            user.CreatedAt,
            user.UpdatedAt,
            user.DeletedAt);
    }

    public static IQueryable<User> LoadUsersQuery(AppDbContext db, bool archive)
    {
        IQueryable<User> query = archive
            ? db.Users.IgnoreQueryFilters().Where(u => u.IsDeleted)
            : db.Users;

        return query.AsNoTracking()
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role);
    }

    public static async Task<bool> RolesExistAsync(
        AppDbContext db,
        IReadOnlyCollection<Guid> roleIds,
        CancellationToken cancellationToken)
    {
        if (roleIds.Count == 0)
        {
            return true;
        }

        var count = await db.Roles.CountAsync(r => roleIds.Contains(r.Id), cancellationToken);
        return count == roleIds.Count;
    }

    public static List<Guid> ParseRoleIds(IReadOnlyList<string>? roleIds)
    {
        var result = new List<Guid>();
        if (roleIds is null)
        {
            return result;
        }

        foreach (var raw in roleIds.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (Guid.TryParse(raw, out var id))
            {
                result.Add(id);
            }
        }

        return result;
    }

    public static string? MapSortField(string? sortBy) =>
        sortBy switch
        {
            "name" => nameof(User.DisplayName),
            "email" => nameof(User.Email),
            "createdAt" => nameof(User.CreatedAt),
            "updatedAt" => nameof(User.UpdatedAt),
            "lastLoginAt" => nameof(User.LastLoginAt),
            "isBlocked" => nameof(User.IsActive),
            _ => sortBy,
        };

    public static async Task<TableQueryResponse<AdminResponse>> PaginateAsync(
        TableQueryRequest body,
        AppDbContext db,
        bool archive,
        CancellationToken cancellationToken)
    {
        var request = body.ToQueryRequest();
        var query = LoadUsersQuery(db, archive);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search;
            query = query.Where(u =>
                u.Email.Contains(search) || u.DisplayName.Contains(search) || u.UserName.Contains(search));
        }

        // Map FE isBlocked filter onto IsActive before ApplyFilters (entity has IsActive, not IsBlocked).
        if (request.Filters is not null
            && request.Filters.TryGetValue("isBlocked", out var blockedFilter)
            && bool.TryParse(blockedFilter.Value, out var isBlocked))
        {
            var wantActive = !isBlocked;
            query = query.Where(u => u.IsActive == wantActive);
            request = new QueryRequest
            {
                Page = request.Page,
                PageSize = request.PageSize,
                SortBy = MapSortField(request.SortBy),
                SortDescending = request.SortDescending,
                Search = request.Search,
                Filters = request.Filters
                    .Where(kv => !kv.Key.Equals("isBlocked", StringComparison.OrdinalIgnoreCase))
                    .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.OrdinalIgnoreCase),
            };
        }
        else
        {
            request = new QueryRequest
            {
                Page = request.Page,
                PageSize = request.PageSize,
                SortBy = MapSortField(request.SortBy),
                SortDescending = request.SortDescending,
                Search = request.Search,
                Filters = request.Filters,
            };
        }

        var filtered = query.ApplyFilters(request).ApplySort(request);
        if (string.IsNullOrWhiteSpace(request.SortBy))
        {
            filtered = filtered.OrderBy(u => u.Email);
        }

        var total = await filtered.CountAsync(cancellationToken);
        var items = await filtered
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        return new TableQueryResponse<AdminResponse>
        {
            Count = total,
            Data = items.Select(ToResponse).ToArray(),
        };
    }
}
