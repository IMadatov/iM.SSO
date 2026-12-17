using FluentValidation;
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using iM.SSO.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using iM.SSO.Api.Auth;
using iM.SSO.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace iM.SSO.Api.Features.Admin.Admins;

public sealed record SetPasswordRequest(string Password);

public sealed class SetPasswordValidator : AbstractValidator<SetPasswordRequest>
{
    public SetPasswordValidator()
    {
        RuleFor(x => x.Password)
            .Must(password => !string.IsNullOrWhiteSpace(password) && password.Length is >= 8 and <= 200)
            .WithMessage("Invalid password.");
    }
}

public sealed class SetAdminPasswordHandler(
    AppDbContext db,
    IPasswordHasher<User> hasher,
    IOperatorTokenService tokens)
{
    public async Task<SuccessResponse?> HandleAsync(
        Guid id,
        SetPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        if (user is null)
        {
            return null;
        }

        user.PasswordHash = hasher.HashPassword(user, request.Password);
        user.UpdatedAt = DateTimeOffset.UtcNow;
        await tokens.RevokeAllSessionsForUserAsync(id, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return new SuccessResponse(true);
    }
}

public static class SetAdminPasswordEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPut("/{id:guid}/password", HandleAsync)
            .WithName("SetAdminPassword")
            .WithSummary("Set operator password")
            .WithDescription(
                "Admin-set password reset (hashed). Returns SuccessResponse. Does not return the new password.")
            .RequireAuthorization(AuthorizationPolicies.CanWriteAdmins)
            .AddEndpointFilter<ValidationEndpointFilter<SetPasswordRequest>>()
            .Produces<SuccessResponse>()
            .Produces(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        [FromBody] SetPasswordRequest request,
        SetAdminPasswordHandler handler,
        CancellationToken cancellationToken)
    {
        var response = await handler.HandleAsync(id, request, cancellationToken);
        return response is null ? Results.NotFound() : Results.Ok(response);
    }
}
