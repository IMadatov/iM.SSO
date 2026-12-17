using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using iM.SSO.Api.Auth;
using Microsoft.AspNetCore.Mvc;

namespace iM.SSO.Api.Features.Admin.Admins;

public sealed record SetRolesRequest(IReadOnlyList<string>? RoleIds);

public enum SetAdminRolesStatus
{
    Ok,
    NotFound,
    MissingRoles,
}

public sealed record SetAdminRolesOutcome(AdminResponse? Admin, SetAdminRolesStatus Status);

public sealed class SetAdminRolesHandler(AppDbContext db)
{
    public async Task<SetAdminRolesOutcome> HandleAsync(
        Guid id,
        SetRolesRequest request,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.UserRoles).FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        if (user is null)
        {
            return new SetAdminRolesOutcome(null, SetAdminRolesStatus.NotFound);
        }

        var roleIds = AdminMappings.ParseRoleIds(request.RoleIds);
        if (!await AdminMappings.RolesExistAsync(db, roleIds, cancellationToken))
        {
            return new SetAdminRolesOutcome(null, SetAdminRolesStatus.MissingRoles);
        }

        db.UserRoles.RemoveRange(user.UserRoles);
        foreach (var roleId in roleIds)
        {
            db.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = roleId });
        }

        user.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        var updated = await AdminMappings.LoadUsersQuery(db, archive: false)
            .FirstAsync(u => u.Id == id, cancellationToken);
        return new SetAdminRolesOutcome(AdminMappings.ToResponse(updated), SetAdminRolesStatus.Ok);
    }
}

public static class SetAdminRolesEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPut("/{id:guid}/role", HandleAsync)
            .WithName("SetAdminRoles")
            .WithSummary("Replace operator roles")
            .WithDescription(
                "Replaces the operator's roleIds entirely (multi-role). Body: { roleIds: guid[] }. " +
                "Effective permissions are the union of assigned roles (+ any user permissions).")
            .RequireAuthorization(AuthorizationPolicies.CanWriteAdmins)
            .Produces<AdminResponse>()
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        [FromBody] SetRolesRequest request,
        SetAdminRolesHandler handler,
        CancellationToken cancellationToken)
    {
        var outcome = await handler.HandleAsync(id, request, cancellationToken);
        return outcome.Status switch
        {
            SetAdminRolesStatus.NotFound => Results.NotFound(),
            SetAdminRolesStatus.MissingRoles => Results.BadRequest(new { error = "One or more roles were not found." }),
            _ => Results.Ok(outcome.Admin),
        };
    }
}
