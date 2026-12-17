using iM.SSO.Api.Auth;
using iM.SSO.Api.Common.Extensions;
using iM.SSO.Api.Common.Queryable;
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using iM.SSO.Shared.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin;

public sealed class RolesEndpointGroup : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/roles").WithTags("AdminRoles");

        group.MapGet("/", ListAsync)
            .WithName("ListRoles")
            .WithSummary("List all roles")
            .WithDescription(
                "Returns every non-archived role with assigned permission keys. " +
                "Requires CanReadRoles. Prefer PaginateRoles for table UIs.")
            .RequireAuthorization(AuthorizationPolicies.CanReadRoles)
            .Produces<RoleResponse[]>();

        group.MapPost("/pagination", PaginateAsync)
            .WithName("PaginateRoles")
            .WithSummary("Paginate roles (table query)")
            .WithDescription(
                "Server-side filter/sort/page over active roles. Body is TableQueryRequest " +
                "(filters, multiSortMeta, first, rows). Returns TableQueryResponse of RoleResponse.")
            .RequireAuthorization(AuthorizationPolicies.CanReadRoles)
            .Produces<TableQueryResponse<RoleResponse>>();

        group.MapPost("/pagination/archive", PaginateArchiveAsync)
            .WithName("PaginateArchivedRoles")
            .WithSummary("Paginate archived roles")
            .WithDescription(
                "Same table query as PaginateRoles but only soft-deleted (archived) roles. " +
                "Use RepairRole to restore.")
            .RequireAuthorization(AuthorizationPolicies.CanReadRoles)
            .Produces<TableQueryResponse<RoleResponse>>();

        group.MapGet("/{id:guid}", GetByIdAsync)
            .WithName("GetRole")
            .WithSummary("Get role by id")
            .WithDescription("Returns one active role including permission keys. 404 if missing or archived.")
            .RequireAuthorization(AuthorizationPolicies.CanReadRoles)
            .Produces<RoleResponse>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapGet("/archive/{id:guid}", GetArchiveByIdAsync)
            .WithName("GetArchivedRole")
            .WithSummary("Get archived role by id")
            .WithDescription("Returns one soft-deleted role. 404 if not found in archive.")
            .RequireAuthorization(AuthorizationPolicies.CanReadRoles)
            .Produces<RoleResponse>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapPost("/", CreateAsync)
            .WithName("CreateRole")
            .WithSummary("Create role")
            .WithDescription(
                "Creates a role with name, description, and permission key list. " +
                "Permission keys must exist in the catalog (ListPermissionCatalog). Requires CanWriteRoles.")
            .RequireAuthorization(AuthorizationPolicies.CanWriteRoles)
            .Produces<RoleResponse>();

        group.MapPut("/{id:guid}", UpdateAsync)
            .WithName("UpdateRole")
            .WithSummary("Update role")
            .WithDescription(
                "Updates name, description, and replaces the role permission set. " +
                "404 if the role is missing or archived.")
            .RequireAuthorization(AuthorizationPolicies.CanWriteRoles)
            .Produces<RoleResponse>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapDelete("/{id:guid}", DeleteAsync)
            .WithName("DeleteRole")
            .WithSummary("Archive (soft-delete) role")
            .WithDescription(
                "Soft-deletes the role. Operators keep UserRole links until reassigned; " +
                "effective permissions drop for archived roles. Use RepairRole to restore.")
            .RequireAuthorization(AuthorizationPolicies.CanWriteRoles)
            .Produces<RoleResponse>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapGet("/repair/{id:guid}", RepairAsync)
            .WithName("RepairRole")
            .WithSummary("Restore archived role")
            .WithDescription("Clears soft-delete on an archived role and returns the restored RoleResponse.")
            .RequireAuthorization(AuthorizationPolicies.CanWriteRoles)
            .Produces<RoleResponse>()
            .Produces(StatusCodes.Status404NotFound);

        app.MapGet("/api/admin/permissions", GetPermissionsAsync)
            .WithName("ListPermissionCatalog")
            .WithSummary("Permission catalog for role editors")
            .WithDescription(
                "Returns grouped permission keys (code catalog) used when creating/updating roles. " +
                "Not stored per-tenant — fixed product catalog. Requires CanReadRoles.")
            .WithTags("AdminRoles")
            .RequireAuthorization(AuthorizationPolicies.CanReadRoles)
            .Produces<PermissionGroup[]>();
    }

    private static async Task<IResult> ListAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        var roles = await db.Roles.AsNoTracking()
            .Include(r => r.Permissions)
            .OrderBy(r => r.Name)
            .ToListAsync(cancellationToken);

        return Results.Ok(roles.Select(ToResponse).ToArray());
    }

    private static Task<IResult> PaginateAsync(
        [FromBody] TableQueryRequest body,
        AppDbContext db,
        CancellationToken cancellationToken) =>
        PaginateCoreAsync(body, db, archive: false, cancellationToken);

    private static Task<IResult> PaginateArchiveAsync(
        [FromBody] TableQueryRequest body,
        AppDbContext db,
        CancellationToken cancellationToken) =>
        PaginateCoreAsync(body, db, archive: true, cancellationToken);

    private static async Task<IResult> PaginateCoreAsync(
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

        // Filter/sort against entity; project after paging via materialization.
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

        return Results.Ok(new TableQueryResponse<RoleResponse>
        {
            Count = total,
            Data = items.Select(ToResponse).ToArray(),
        });
    }

    private static async Task<IResult> GetByIdAsync(
        Guid id,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var role = await db.Roles.AsNoTracking()
            .Include(r => r.Permissions)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        return role is null ? Results.NotFound() : Results.Ok(ToResponse(role));
    }

    private static async Task<IResult> GetArchiveByIdAsync(
        Guid id,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var role = await db.Roles.IgnoreQueryFilters().AsNoTracking()
            .Include(r => r.Permissions)
            .FirstOrDefaultAsync(r => r.Id == id && r.IsDeleted, cancellationToken);
        return role is null ? Results.NotFound() : Results.Ok(ToResponse(role));
    }

    private static async Task<IResult> CreateAsync(
        [FromBody] RoleWriteRequest request,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return Results.BadRequest(new { error = "Name is required." });
        }

        var permissions = request.Permissions ?? [];
        if (!TryValidatePermissions(permissions, out var error))
        {
            return Results.BadRequest(new { error });
        }

        var name = request.Name.Trim();
        var normalized = name.ToUpperInvariant();
        if (await db.Roles.AnyAsync(r => r.NormalizedName == normalized, cancellationToken))
        {
            return Results.Conflict(new { error = "Role name already exists." });
        }

        var now = DateTimeOffset.UtcNow;
        var role = new Role
        {
            Id = Guid.NewGuid(),
            Name = name,
            NormalizedName = normalized,
            CreatedAt = now,
            UpdatedAt = now,
        };
        foreach (var permission in permissions.Distinct(StringComparer.Ordinal))
        {
            role.Permissions.Add(new RolePermission { RoleId = role.Id, Permission = permission });
        }

        db.Roles.Add(role);
        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(ToResponse(role));
    }

    private static async Task<IResult> UpdateAsync(
        Guid id,
        [FromBody] RoleWriteRequest request,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var role = await db.Roles.Include(r => r.Permissions).FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (role is null)
        {
            return Results.NotFound();
        }

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return Results.BadRequest(new { error = "Name is required." });
        }

        var permissions = request.Permissions ?? [];
        if (!TryValidatePermissions(permissions, out var error))
        {
            return Results.BadRequest(new { error });
        }

        var name = request.Name.Trim();
        var normalized = name.ToUpperInvariant();
        if (await db.Roles.AnyAsync(r => r.NormalizedName == normalized && r.Id != id, cancellationToken))
        {
            return Results.Conflict(new { error = "Role name already exists." });
        }

        role.Name = name;
        role.NormalizedName = normalized;
        role.UpdatedAt = DateTimeOffset.UtcNow;

        db.RolePermissions.RemoveRange(role.Permissions);
        role.Permissions.Clear();
        foreach (var permission in permissions.Distinct(StringComparer.Ordinal))
        {
            role.Permissions.Add(new RolePermission { RoleId = role.Id, Permission = permission });
        }

        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(ToResponse(role));
    }

    private static async Task<IResult> DeleteAsync(
        Guid id,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var role = await db.Roles.Include(r => r.Permissions).FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (role is null)
        {
            return Results.NotFound();
        }

        role.SoftDelete(DateTimeOffset.UtcNow, updatedBy: null);
        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(ToResponse(role));
    }

    private static async Task<IResult> RepairAsync(
        Guid id,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var role = await db.Roles.IgnoreQueryFilters()
            .Include(r => r.Permissions)
            .FirstOrDefaultAsync(r => r.Id == id && r.IsDeleted, cancellationToken);
        if (role is null)
        {
            return Results.NotFound();
        }

        role.IsDeleted = false;
        role.DeletedAt = null;
        role.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(ToResponse(role));
    }

    private static IResult GetPermissionsAsync() =>
        Results.Ok(Permissions.CatalogGroups());

    private static bool TryValidatePermissions(IReadOnlyList<string> permissions, out string? error)
    {
        foreach (var permission in permissions)
        {
            if (string.IsNullOrWhiteSpace(permission) || !Permissions.IsKnown(permission))
            {
                error = $"Unknown permission: {permission}";
                return false;
            }
        }

        error = null;
        return true;
    }

    private static RoleResponse ToResponse(Role role) =>
        new(
            role.Id.ToString(),
            role.Name,
            role.Permissions.Select(p => p.Permission).OrderBy(p => p, StringComparer.Ordinal).ToArray(),
            role.CreatedAt,
            role.UpdatedAt,
            role.DeletedAt);
}
