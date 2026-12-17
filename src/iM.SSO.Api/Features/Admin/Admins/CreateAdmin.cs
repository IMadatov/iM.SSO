using FluentValidation;
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using iM.SSO.Api.Auth;
using iM.SSO.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace iM.SSO.Api.Features.Admin.Admins;

public sealed record AdminCreateRequest(
    string Email,
    string Name,
    string Password,
    IReadOnlyList<string>? RoleIds);

public sealed class AdminCreateValidator : AbstractValidator<AdminCreateRequest>
{
    public AdminCreateValidator()
    {
        RuleFor(x => x)
            .Must(x =>
                !string.IsNullOrWhiteSpace(x.Email)
                && !string.IsNullOrWhiteSpace(x.Name)
                && !string.IsNullOrWhiteSpace(x.Password)
                && x.Password.Length is >= 8 and <= 200
                && x.Name.Trim().Length <= 120)
            .WithMessage("Invalid admin payload.");
    }
}

public enum CreateAdminStatus
{
    Created,
    DuplicateEmail,
    MissingRoles,
}

public sealed record CreateAdminOutcome(AdminResponse? Admin, CreateAdminStatus Status);

public sealed class CreateAdminHandler(AppDbContext db, IPasswordHasher<User> hasher)
{
    public async Task<CreateAdminOutcome> HandleAsync(AdminCreateRequest request, CancellationToken cancellationToken)
    {
        var email = request.Email.Trim();
        var normalizedEmail = email.ToUpperInvariant();
        if (await db.Users.AnyAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken))
        {
            return new CreateAdminOutcome(null, CreateAdminStatus.DuplicateEmail);
        }

        var roleIds = AdminMappings.ParseRoleIds(request.RoleIds);
        if (!await AdminMappings.RolesExistAsync(db, roleIds, cancellationToken))
        {
            return new CreateAdminOutcome(null, CreateAdminStatus.MissingRoles);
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

        var created = await AdminMappings.LoadUsersQuery(db, archive: false)
            .FirstAsync(u => u.Id == user.Id, cancellationToken);
        return new CreateAdminOutcome(AdminMappings.ToResponse(created), CreateAdminStatus.Created);
    }
}

public static class CreateAdminEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/", HandleAsync)
            .WithName("CreateAdmin")
            .WithSummary("Create operator")
            .WithDescription(
                "Creates an operator with email, display name, password, and roleIds (multi-role). " +
                "Requires CanWriteAdmins. Password is hashed; never returned in responses.")
            .RequireAuthorization(AuthorizationPolicies.CanWriteAdmins)
            .AddEndpointFilter<ValidationEndpointFilter<AdminCreateRequest>>()
            .Produces<AdminResponse>();
    }

    private static async Task<IResult> HandleAsync(
        [FromBody] AdminCreateRequest request,
        CreateAdminHandler handler,
        CancellationToken cancellationToken)
    {
        var outcome = await handler.HandleAsync(request, cancellationToken);
        return outcome.Status switch
        {
            CreateAdminStatus.DuplicateEmail => Results.Conflict(new { error = "Email already exists." }),
            CreateAdminStatus.MissingRoles => Results.BadRequest(new { error = "One or more roles were not found." }),
            _ => Results.Ok(outcome.Admin),
        };
    }
}
