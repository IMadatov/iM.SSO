using FluentValidation;
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using iM.SSO.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace iM.SSO.Api.Features.EndUsers;

public sealed record RegisterRequest(
    string? UserName,
    string? Email,
    string? Password,
    string? DisplayName);

public sealed class RegisterValidator : AbstractValidator<RegisterRequest>
{
    private const string InvalidPayload = "Invalid registration payload.";

    public RegisterValidator()
    {
        RuleFor(x => x).Custom((request, context) =>
        {
            var userName = request.UserName?.Trim() ?? string.Empty;
            var email = request.Email?.Trim() ?? string.Empty;
            var password = request.Password?.Trim() ?? string.Empty;
            var displayName = request.DisplayName?.Trim() ?? string.Empty;

            if (!IsValid(userName, email, password, displayName))
            {
                context.AddFailure(InvalidPayload);
            }
        });
    }

    private static bool IsValid(string userName, string email, string password, string displayName)
    {
        if (userName.Length is < 3 or > 128)
        {
            return false;
        }

        if (email.Length is < 1 or > 256 || !LooksLikeEmail(email))
        {
            return false;
        }

        if (password.Length is < 8 or > 200)
        {
            return false;
        }

        if (displayName.Length is < 1 or > 256)
        {
            return false;
        }

        return true;
    }

    private static bool LooksLikeEmail(string email)
    {
        if (email.Contains(' '))
        {
            return false;
        }

        var at = email.IndexOf('@');
        return at > 0 && at == email.LastIndexOf('@') && at < email.Length - 1;
    }
}

public sealed record RegisterResponse(
    Guid Id,
    string UserName,
    string Email,
    string DisplayName);

public enum RegisterConflict
{
    None,
    UserName,
    Email,
}

public sealed record RegisterOutcome(
    RegisterResponse? Created,
    RegisterConflict Conflict);

public sealed class RegisterHandler(
    AppDbContext db,
    IPasswordHasher<EndUser> hasher)
{
    public async Task<RegisterOutcome> HandleAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        var userName = request.UserName?.Trim() ?? string.Empty;
        var email = request.Email?.Trim() ?? string.Empty;
        var password = request.Password?.Trim() ?? string.Empty;
        var displayName = request.DisplayName?.Trim() ?? string.Empty;

        var normalizedUserName = userName.ToUpperInvariant();
        var normalizedEmail = email.ToUpperInvariant();

        if (await db.EndUsers.IgnoreQueryFilters()
                .AnyAsync(u => u.NormalizedUserName == normalizedUserName, cancellationToken))
        {
            return new RegisterOutcome(null, RegisterConflict.UserName);
        }

        if (await db.EndUsers.IgnoreQueryFilters()
                .AnyAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken))
        {
            return new RegisterOutcome(null, RegisterConflict.Email);
        }

        var user = new EndUser
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            NormalizedUserName = normalizedUserName,
            Email = email,
            NormalizedEmail = normalizedEmail,
            DisplayName = displayName,
            IsActive = true,
        };
        user.PasswordHash = hasher.HashPassword(user, password);
        db.EndUsers.Add(user);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsPostgresUniqueViolation(ex))
        {
            db.Entry(user).State = EntityState.Detached;

            var mapped = TryMapEndUserUniqueViolationConflict(ex);
            if (mapped is not null)
            {
                return mapped;
            }

            return await ResolveEndUserUniqueViolationConflictAsync(
                normalizedUserName, normalizedEmail, cancellationToken);
        }

        return new RegisterOutcome(
            new RegisterResponse(user.Id, user.UserName, user.Email, user.DisplayName),
            RegisterConflict.None);
    }

    private static bool IsPostgresUniqueViolation(DbUpdateException ex)
    {
        for (Exception? current = ex; current is not null; current = current.InnerException)
        {
            if (current is PostgresException pg && pg.SqlState == PostgresErrorCodes.UniqueViolation)
            {
                return true;
            }
        }

        return false;
    }

    private static RegisterOutcome? TryMapEndUserUniqueViolationConflict(DbUpdateException ex)
    {
        var constraint = FindPostgresConstraintName(ex);
        if (constraint is null)
        {
            return null;
        }

        if (constraint.Contains("NormalizedUserName", StringComparison.OrdinalIgnoreCase))
        {
            return new RegisterOutcome(null, RegisterConflict.UserName);
        }

        if (constraint.Contains("NormalizedEmail", StringComparison.OrdinalIgnoreCase))
        {
            return new RegisterOutcome(null, RegisterConflict.Email);
        }

        return null;
    }

    private async Task<RegisterOutcome> ResolveEndUserUniqueViolationConflictAsync(
        string normalizedUserName,
        string normalizedEmail,
        CancellationToken cancellationToken)
    {
        if (await db.EndUsers.IgnoreQueryFilters()
                .AnyAsync(u => u.NormalizedUserName == normalizedUserName, cancellationToken))
        {
            return new RegisterOutcome(null, RegisterConflict.UserName);
        }

        if (await db.EndUsers.IgnoreQueryFilters()
                .AnyAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken))
        {
            return new RegisterOutcome(null, RegisterConflict.Email);
        }

        return new RegisterOutcome(null, RegisterConflict.UserName);
    }

    private static string? FindPostgresConstraintName(DbUpdateException ex)
    {
        for (Exception? current = ex; current is not null; current = current.InnerException)
        {
            if (current is PostgresException pg && !string.IsNullOrEmpty(pg.ConstraintName))
            {
                return pg.ConstraintName;
            }
        }

        return null;
    }
}

public static class RegisterEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/register", HandleAsync)
            .WithName("RegisterEndUser")
            .WithSummary("Register a department end-user")
            .WithDescription(
                "Creates an end-user account. Anonymous. Returns id, username, email, and display name. " +
                "Does not sign in or issue tokens. 400 if the payload is invalid. 409 if username or email is taken.")
            .AllowAnonymous()
            .AddEndpointFilter<ValidationEndpointFilter<RegisterRequest>>()
            .Produces<RegisterResponse>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status409Conflict);
    }

    private static async Task<IResult> HandleAsync(
        [FromBody] RegisterRequest request,
        RegisterHandler handler,
        CancellationToken cancellationToken)
    {
        var outcome = await handler.HandleAsync(request, cancellationToken);
        return outcome.Conflict switch
        {
            RegisterConflict.UserName => Results.Conflict(new { error = "Username already exists.", field = "userName" }),
            RegisterConflict.Email => Results.Conflict(new { error = "Email already exists.", field = "email" }),
            _ => Results.Json(outcome.Created, statusCode: StatusCodes.Status201Created),
        };
    }
}
