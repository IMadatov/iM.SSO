using iM.SSO.Api.Common.Queryable;
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Roles;

public static class RoleMappings
{
    public static RoleResponse ToResponse(Role role) =>
        new(
            role.Id.ToString(),
            role.Name,
            role.Permissions.Select(p => p.Permission).OrderBy(p => p, StringComparer.Ordinal).ToArray(),
            role.CreatedAt,
            role.UpdatedAt,
            role.DeletedAt);

    public static async Task<TableQueryResponse<RoleResponse>> PaginateAsync(
        TableQueryRequest body,
        AppDbContext db,
        bool archive,
        CancellationToken cancellationToken)
    {
        var request = body.ToQueryRequest();
        IQueryable<Role> query = archive
            ? db.Roles.IgnoreQueryFilters().Where(r => r.IsDeleted)
            : db.Roles;

        query = query.AsNoTracking().Include(r => r.Permissions);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search;
            query = query.Where(r => r.Name.Contains(search));
        }

        var filtered = query.ApplyFilters(request).ApplySort(request);
        if (string.IsNullOrWhiteSpace(request.SortBy))
        {
            filtered = filtered.OrderBy(r => r.Name);
        }

        var pageSize = request.PageSize;
        var page = request.Page;
        var total = await filtered.CountAsync(cancellationToken);
        var items = await filtered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new TableQueryResponse<RoleResponse>
        {
            Count = total,
            Data = items.Select(ToResponse).ToArray(),
        };
    }
}
