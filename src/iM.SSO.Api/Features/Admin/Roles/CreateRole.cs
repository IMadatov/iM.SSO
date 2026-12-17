using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using iM.SSO.Api.Auth;
using iM.SSO.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace iM.SSO.Api.Features.Admin.Roles;

public sealed record CreateRoleOutcome(RoleResponse? Created, bool DuplicateName);

public sealed class CreateRoleHandler(AppDbContext db)
{
    public async Task<CreateRoleOutcome> HandleAsync(RoleWriteRequest request, CancellationToken cancellationToken)
    {
        var permissions = request.Permissions ?? [];
        var name = request.Name.Trim();
        var normalized = name.ToUpperInvariant();
        if (await db.Roles.AnyAsync(r => r.NormalizedName == normalized, cancellationToken))
        {
            return new CreateRoleOutcome(null, true);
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
        return new CreateRoleOutcome(RoleMappings.ToResponse(role), false);
    }
}

public static class CreateRoleEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/", HandleAsync)
            .WithName("CreateRole")
            .WithSummary("Create role")
            .WithDescription(
                "Creates a role with name, description, and permission key list. " +
                "Permission keys must exist in the catalog (ListPermissionCatalog). Requires CanWriteRoles.")
            .RequireAuthorization(AuthorizationPolicies.CanWriteRoles)
            .AddEndpointFilter<ValidationEndpointFilter<RoleWriteRequest>>()
            .Produces<RoleResponse>();
    }

    private static async Task<IResult> HandleAsync(
        [FromBody] RoleWriteRequest request,
        CreateRoleHandler handler,
        CancellationToken cancellationToken)
    {
        var outcome = await handler.HandleAsync(request, cancellationToken);
        return outcome.DuplicateName
            ? Results.Conflict(new { error = "Role name already exists." })
            : Results.Ok(outcome.Created);
    }
}
