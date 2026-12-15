using iM.SSO.Api.Common.Extensions;
using iM.SSO.Api.Common.Identity;
using iM.SSO.Api.Common.Persistence;
using iM.SSO.Api.Common.Persistence.Entities;
using iM.SSO.Api.Common.Queryable;
using iM.SSO.Api.Common.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin;

public sealed class AdminsEndpointGroup : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/admins").WithTags("AdminOperators");

        group.MapGet("/", ListAsync)
            .WithName("ListAdmins")
            .WithSummary("List all operators")
            .WithDescription(
                "Returns every non-archived operator with roleIds/roleNames. " +
                "Requires CanReadAdmins. Prefer PaginateAdmins for table UIs.")
            .RequireAuthorization(AuthorizationPolicies.CanReadAdmins)
            .Produces<AdminResponse[]>();

        group.MapPost("/pagination", PaginateAsync)
            .WithName("PaginateAdmins")
            .WithSummary("Paginate operators (table query)")
            .WithDescription(
                "Server-side filter/sort/page over active operators. Body is TableQueryRequest. " +
                "Returns TableQueryResponse of AdminResponse (includes roleIds).")
            .RequireAuthorization(AuthorizationPolicies.CanReadAdmins)
            .Produces<TableQueryResponse<AdminResponse>>();

        group.MapPost("/pagination/archive", PaginateArchiveAsync)
            .WithName("PaginateArchivedAdmins")
            .WithSummary("Paginate archived operators")
            .WithDescription(
                "Same table query as PaginateAdmins but only soft-deleted operators. Use RepairAdmin to restore.")
            .RequireAuthorization(AuthorizationPolicies.CanReadAdmins)
            .Produces<TableQueryResponse<AdminResponse>>();

        group.MapGet("/{id:guid}", GetByIdAsync)
            .WithName("GetAdmin")
            .WithSummary("Get operator by id")
            .WithDescription("Returns one active operator including roleIds and roleNames. 404 if missing or archived.")
            .RequireAuthorization(AuthorizationPolicies.CanReadAdmins)
            .Produces<AdminResponse>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapGet("/archive/{id:guid}", GetArchiveByIdAsync)
            .WithName("GetArchivedAdmin")
            .WithSummary("Get archived operator by id")
            .WithDescription("Returns one soft-deleted operator. 404 if not found in archive.")
            .RequireAuthorization(AuthorizationPolicies.CanReadAdmins)
            .Produces<AdminResponse>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapPost("/", CreateAsync)
            .WithName("CreateAdmin")
            .WithSummary("Create operator")
            .WithDescription(
                "Creates an operator with email, display name, password, and roleIds (multi-role). " +
                "Requires CanWriteAdmins. Password is hashed; never returned in responses.")
            .RequireAuthorization(AuthorizationPolicies.CanWriteAdmins)
            .Produces<AdminResponse>();

        group.MapPut("/{id:guid}", UpdateAsync)
            .WithName("UpdateAdmin")
            .WithSummary("Update operator")
            .WithDescription(
                "Updates display name, email, and roleIds. Does not change password (use SetAdminPassword) " +
                "or blocked flag (use SetAdminBlocked). 404 if missing or archived.")
            .RequireAuthorization(AuthorizationPolicies.CanWriteAdmins)
            .Produces<AdminResponse>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapDelete("/{id:guid}", DeleteAsync)
            .WithName("DeleteAdmin")
            .WithSummary("Archive (soft-delete) operator")
            .WithDescription(
                "Soft-deletes the operator and typically revokes sessions. Use RepairAdmin to restore.")
            .RequireAuthorization(AuthorizationPolicies.CanWriteAdmins)
            .Produces<AdminResponse>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapGet("/repair/{id:guid}", RepairAsync)
            .WithName("RepairAdmin")
            .WithSummary("Restore archived operator")
            .WithDescription("Clears soft-delete on an archived operator and returns the restored AdminResponse.")
            .RequireAuthorization(AuthorizationPolicies.CanWriteAdmins)
            .Produces<AdminResponse>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapPut("/{id:guid}/block", SetBlockedAsync)
            .WithName("SetAdminBlocked")
            .WithSummary("Block or unblock operator")
            .WithDescription(
                "Sets isBlocked. Blocked operators cannot sign in; existing sessions should be revoked separately if needed.")
            .RequireAuthorization(AuthorizationPolicies.CanWriteAdmins)
            .Produces<AdminResponse>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapPut("/{id:guid}/role", SetRolesAsync)
            .WithName("SetAdminRoles")
            .WithSummary("Replace operator roles")
            .WithDescription(
                "Replaces the operator's roleIds entirely (multi-role). Body: { roleIds: guid[] }. " +
                "Effective permissions are the union of assigned roles (+ any user permissions).")
            .RequireAuthorization(AuthorizationPolicies.CanWriteAdmins)
            .Produces<AdminResponse>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapPut("/{id:guid}/password", SetPasswordAsync)
            .WithName("SetAdminPassword")
            .WithSummary("Set operator password")
            .WithDescription(
                "Admin-set password reset (hashed). Returns SuccessResponse. Does not return the new password.")
            .RequireAuthorization(AuthorizationPolicies.CanWriteAdmins)
            .Produces<SuccessResponse>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapGet("/{id:guid}/sessions", ListSessionsAsync)
            .WithName("ListAdminSessions")
            .WithSummary("List operator refresh sessions")
            .WithDescription("Lists active/known refresh sessions for the operator (device, created, last used).")
            .RequireAuthorization(AuthorizationPolicies.CanReadAdmins)
            .Produces<SessionResponse[]>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapDelete("/{id:guid}/sessions", RevokeAllSessionsAsync)
            .WithName("RevokeAdminSessions")
            .WithSummary("Revoke all operator sessions")
            .WithDescription("Revokes every refresh session for the operator. Returns revoked count.")
            .RequireAuthorization(AuthorizationPolicies.CanWriteAdmins)
            .Produces<RevokedCountResponse>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapDelete("/{id:guid}/sessions/{sessionId:guid}", RevokeSessionAsync)
            .WithName("RevokeAdminSession")
            .WithSummary("Revoke one operator session")
            .WithDescription("Revokes a single refresh session by sessionId. 404 if operator or session missing.")
            .RequireAuthorization(AuthorizationPolicies.CanWriteAdmins)
            .Produces<SuccessResponse>()
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> ListAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        var users = await LoadUsersQuery(db, archive: false)
            .OrderBy(u => u.Email)
            .ToListAsync(cancellationToken);
        return Results.Ok(users.Select(ToResponse).ToArray());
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

        return Results.Ok(new TableQueryResponse<AdminResponse>
        {
            Count = total,
            Data = items.Select(ToResponse).ToArray(),
        });
    }

    private static async Task<IResult> GetByIdAsync(Guid id, AppDbContext db, CancellationToken cancellationToken)
    {
        var user = await LoadUsersQuery(db, archive: false)
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        return user is null ? Results.NotFound() : Results.Ok(ToResponse(user));
    }

    private static async Task<IResult> GetArchiveByIdAsync(Guid id, AppDbContext db, CancellationToken cancellationToken)
    {
        var user = await LoadUsersQuery(db, archive: true)
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        return user is null ? Results.NotFound() : Results.Ok(ToResponse(user));
    }

    private static async Task<IResult> CreateAsync(
        [FromBody] AdminCreateRequest request,
        AppDbContext db,
        IPasswordHasher<User> hasher,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Email)
            || string.IsNullOrWhiteSpace(request.Name)
            || string.IsNullOrWhiteSpace(request.Password)
            || request.Password.Length is < 8 or > 200
            || request.Name.Trim().Length > 120)
        {
            return Results.BadRequest(new { error = "Invalid admin payload." });
        }

        var email = request.Email.Trim();
        var normalizedEmail = email.ToUpperInvariant();
        if (await db.Users.AnyAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken))
        {
            return Results.Conflict(new { error = "Email already exists." });
        }

        var roleIds = ParseRoleIds(request.RoleIds);
        if (!await RolesExistAsync(db, roleIds, cancellationToken))
        {
            return Results.BadRequest(new { error = "One or more roles were not found." });
        }

        var now = DateTimeOffset.UtcNow;
        var userName = email;
        var user = new User
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            NormalizedUserName = userName.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = normalizedEmail,
            DisplayName = request.Name.Trim(),
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now,
        };
        user.PasswordHash = hasher.HashPassword(user, request.Password);
        db.Users.Add(user);
        foreach (var roleId in roleIds)
        {
            db.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = roleId });
        }

        await db.SaveChangesAsync(cancellationToken);

        var created = await LoadUsersQuery(db, archive: false)
            .FirstAsync(u => u.Id == user.Id, cancellationToken);
        return Results.Ok(ToResponse(created));
    }

    private static async Task<IResult> UpdateAsync(
        Guid id,
        [FromBody] AdminUpdateRequest request,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.UserRoles).FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        if (user is null)
        {
            return Results.NotFound();
        }

        if (request.Email is not null)
        {
            if (string.IsNullOrWhiteSpace(request.Email))
            {
                return Results.BadRequest(new { error = "Email is required." });
            }

            var email = request.Email.Trim();
            var normalizedEmail = email.ToUpperInvariant();
            if (await db.Users.AnyAsync(u => u.NormalizedEmail == normalizedEmail && u.Id != id, cancellationToken))
            {
                return Results.Conflict(new { error = "Email already exists." });
            }

            user.Email = email;
            user.NormalizedEmail = normalizedEmail;
            user.UserName = email;
            user.NormalizedUserName = normalizedEmail;
        }

        if (request.Name is not null)
        {
            if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 120)
            {
                return Results.BadRequest(new { error = "Invalid name." });
            }

            user.DisplayName = request.Name.Trim();
        }

        if (request.RoleIds is not null)
        {
            var roleIds = ParseRoleIds(request.RoleIds);
            if (!await RolesExistAsync(db, roleIds, cancellationToken))
            {
                return Results.BadRequest(new { error = "One or more roles were not found." });
            }

            db.UserRoles.RemoveRange(user.UserRoles);
            foreach (var roleId in roleIds)
            {
                db.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = roleId });
            }
        }

        user.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        var updated = await LoadUsersQuery(db, archive: false)
            .FirstAsync(u => u.Id == id, cancellationToken);
        return Results.Ok(ToResponse(updated));
    }

    private static async Task<IResult> DeleteAsync(Guid id, AppDbContext db, IOperatorTokenService tokens, CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.UserRoles).FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        if (user is null)
        {
            return Results.NotFound();
        }

        user.SoftDelete(DateTimeOffset.UtcNow, updatedBy: null);
        user.IsActive = false;
        await tokens.RevokeAllSessionsForUserAsync(id, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        var deleted = await LoadUsersQuery(db, archive: true)
            .FirstAsync(u => u.Id == id, cancellationToken);
        return Results.Ok(ToResponse(deleted));
    }

    private static async Task<IResult> RepairAsync(Guid id, AppDbContext db, CancellationToken cancellationToken)
    {
        var user = await db.Users.IgnoreQueryFilters()
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Id == id && u.IsDeleted, cancellationToken);
        if (user is null)
        {
            return Results.NotFound();
        }

        user.IsDeleted = false;
        user.DeletedAt = null;
        user.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(ToResponse(user));
    }

    private static async Task<IResult> SetBlockedAsync(
        Guid id,
        [FromBody] SetBlockedRequest request,
        AppDbContext db,
        IOperatorTokenService tokens,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        if (user is null)
        {
            return Results.NotFound();
        }

        user.IsActive = !request.IsBlocked;
        user.UpdatedAt = DateTimeOffset.UtcNow;
        if (request.IsBlocked)
        {
            await tokens.RevokeAllSessionsForUserAsync(id, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(ToResponse(user));
    }

    private static async Task<IResult> SetRolesAsync(
        Guid id,
        [FromBody] SetRolesRequest request,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.UserRoles).FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        if (user is null)
        {
            return Results.NotFound();
        }

        var roleIds = ParseRoleIds(request.RoleIds);
        if (!await RolesExistAsync(db, roleIds, cancellationToken))
        {
            return Results.BadRequest(new { error = "One or more roles were not found." });
        }

        db.UserRoles.RemoveRange(user.UserRoles);
        foreach (var roleId in roleIds)
        {
            db.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = roleId });
        }

        user.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        var updated = await LoadUsersQuery(db, archive: false)
            .FirstAsync(u => u.Id == id, cancellationToken);
        return Results.Ok(ToResponse(updated));
    }

    private static async Task<IResult> SetPasswordAsync(
        Guid id,
        [FromBody] SetPasswordRequest request,
        AppDbContext db,
        IPasswordHasher<User> hasher,
        IOperatorTokenService tokens,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length is < 8 or > 200)
        {
            return Results.BadRequest(new { error = "Invalid password." });
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        if (user is null)
        {
            return Results.NotFound();
        }

        user.PasswordHash = hasher.HashPassword(user, request.Password);
        user.UpdatedAt = DateTimeOffset.UtcNow;
        await tokens.RevokeAllSessionsForUserAsync(id, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(new SuccessResponse(true));
    }

    private static async Task<IResult> ListSessionsAsync(Guid id, AppDbContext db, CancellationToken cancellationToken)
    {
        if (!await db.Users.AnyAsync(u => u.Id == id, cancellationToken))
        {
            return Results.NotFound();
        }

        var now = DateTimeOffset.UtcNow;
        var tokens = await db.OperatorRefreshTokens.AsNoTracking()
            .Where(t => t.UserId == id && t.RevokedAt == null && t.ExpiresAt > now)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync(cancellationToken);

        var sessions = tokens
            .GroupBy(t => t.SessionId)
            .Select(g =>
            {
                var latest = g.OrderByDescending(t => t.CreatedAt).First();
                return new SessionResponse(
                    latest.SessionId.ToString(),
                    latest.SessionId.ToString(),
                    DeviceName: null,
                    Platform: null,
                    Os: null,
                    AppVersion: null,
                    Ip: null,
                    UserAgent: null,
                    latest.CreatedAt,
                    LastUsedAt: latest.UpdatedAt,
                    latest.ExpiresAt,
                    IsCurrent: false);
            })
            .ToArray();

        return Results.Ok(sessions);
    }

    private static async Task<IResult> RevokeAllSessionsAsync(
        Guid id,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        if (!await db.Users.AnyAsync(u => u.Id == id, cancellationToken))
        {
            return Results.NotFound();
        }

        var now = DateTimeOffset.UtcNow;
        var active = await db.OperatorRefreshTokens
            .Where(t => t.UserId == id && t.RevokedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var token in active)
        {
            token.RevokedAt = now;
            token.UpdatedAt = now;
        }

        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(new RevokedCountResponse(active.Count));
    }

    private static async Task<IResult> RevokeSessionAsync(
        Guid id,
        Guid sessionId,
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        if (!await db.Users.AnyAsync(u => u.Id == id, cancellationToken))
        {
            return Results.NotFound();
        }

        var now = DateTimeOffset.UtcNow;
        var tokens = await db.OperatorRefreshTokens
            .Where(t => t.UserId == id && t.SessionId == sessionId && t.RevokedAt == null)
            .ToListAsync(cancellationToken);
        if (tokens.Count == 0)
        {
            return Results.NotFound();
        }

        foreach (var token in tokens)
        {
            token.RevokedAt = now;
            token.UpdatedAt = now;
        }

        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(new SuccessResponse(true));
    }

    private static IQueryable<User> LoadUsersQuery(AppDbContext db, bool archive)
    {
        IQueryable<User> query = archive
            ? db.Users.IgnoreQueryFilters().Where(u => u.IsDeleted)
            : db.Users;

        return query.AsNoTracking()
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role);
    }

    private static async Task<bool> RolesExistAsync(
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

    private static List<Guid> ParseRoleIds(IReadOnlyList<string>? roleIds)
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

    private static string? MapSortField(string? sortBy) =>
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

    private static AdminResponse ToResponse(User user)
    {
        var roles = user.UserRoles
            .Where(ur => ur.Role is not null && !ur.Role.IsDeleted)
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
}
