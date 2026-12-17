using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using iM.SSO.Api.Auth;
using Microsoft.AspNetCore.Mvc;

namespace iM.SSO.Api.Features.Admin.Admins;

public sealed record SetBlockedRequest(bool IsBlocked);

public sealed class SetAdminBlockedHandler(AppDbContext db, IOperatorTokenService tokens)
{
    public async Task<AdminResponse?> HandleAsync(
        Guid id,
        SetBlockedRequest request,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        if (user is null)
        {
            return null;
        }

        user.IsActive = !request.IsBlocked;
        user.UpdatedAt = DateTimeOffset.UtcNow;
        if (request.IsBlocked)
        {
            await tokens.RevokeAllSessionsForUserAsync(id, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        return AdminMappings.ToResponse(user);
    }
}

public static class SetAdminBlockedEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPut("/{id:guid}/block", HandleAsync)
            .WithName("SetAdminBlocked")
            .WithSummary("Block or unblock operator")
            .WithDescription(
                "Sets isBlocked. Blocked operators cannot sign in; existing sessions should be revoked separately if needed.")
            .RequireAuthorization(AuthorizationPolicies.CanWriteAdmins)
            .Produces<AdminResponse>()
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        [FromBody] SetBlockedRequest request,
        SetAdminBlockedHandler handler,
        CancellationToken cancellationToken)
    {
        var admin = await handler.HandleAsync(id, request, cancellationToken);
        return admin is null ? Results.NotFound() : Results.Ok(admin);
    }
}
