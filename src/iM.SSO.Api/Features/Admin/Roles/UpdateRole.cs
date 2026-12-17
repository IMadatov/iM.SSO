using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using iM.SSO.Api.Auth;
using iM.SSO.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace iM.SSO.Api.Features.Admin.Roles;

public enum UpdateRoleStatus
{
    Ok,
    NotFound,
    DuplicateName,
}

public sealed record UpdateRoleOutcome(RoleResponse? Role, UpdateRoleStatus Status);

public sealed class UpdateRoleHandler(AppDbContext db)
{
    public async Task<UpdateRoleOutcome> HandleAsync(
        Guid id,
        RoleWriteRequest request,
        CancellationToken cancellationToken)
    {
        var role = await db.Roles.Include(r => r.Permissions).FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (role is null)
        {
            return new UpdateRoleOutcome(null, UpdateRoleStatus.NotFound);
        }

        var permissions = request.Permissions ?? [];
        var name = request.Name.Trim();
        var normalized = name.ToUpperInvariant();
        if (await db.Roles.AnyAsync(r => r.NormalizedName == normalized && r.Id != id, cancellationToken))
        {
            return new UpdateRoleOutcome(null, UpdateRoleStatus.DuplicateName);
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
        return new UpdateRoleOutcome(RoleMappings.ToResponse(role), UpdateRoleStatus.Ok);
    }
}

public static class UpdateRoleEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPut("/{id:guid}", HandleAsync)
            .WithName("UpdateRole")
            .WithSummary("Update role")
            .WithDescription(
                "Updates name, description, and replaces the role permission set. " +
                "404 if the role is missing or archived.")
            .RequireAuthorization(AuthorizationPolicies.CanWriteRoles)
            .AddEndpointFilter<ValidationEndpointFilter<RoleWriteRequest>>()
            .Produces<RoleResponse>()
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        [FromBody] RoleWriteRequest request,
        UpdateRoleHandler handler,
        CancellationToken cancellationToken)
    {
        var outcome = await handler.HandleAsync(id, request, cancellationToken);
        return outcome.Status switch
        {
            UpdateRoleStatus.NotFound => Results.NotFound(),
            UpdateRoleStatus.DuplicateName => Results.Conflict(new { error = "Role name already exists." }),
            _ => Results.Ok(outcome.Role),
        };
    }
}
