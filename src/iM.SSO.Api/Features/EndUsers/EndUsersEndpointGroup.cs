using iM.SSO.Api.Common.Extensions;
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace iM.SSO.Api.Features.EndUsers;

public sealed class EndUsersEndpointGroup : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/end-users").WithTags("EndUsers");

        group.MapPost("/register", RegisterAsync)
            .WithName("RegisterEndUser")
            .WithSummary("Register a department end-user")
            .WithDescription(
                "Creates an end-user account. Anonymous. Returns id, username, email, and display name. " +
                "Does not sign in or issue tokens. 400 if the payload is invalid. 409 if username or email is taken.")
            .AllowAnonymous()
            .Produces<EndUserRegisterResponse>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status409Conflict);
    }

    private static async Task<IResult> RegisterAsync(
        [FromBody] EndUserRegisterRequest request,
        AppDbContext db,
        IPasswordHasher<EndUser> hasher,
        CancellationToken cancellationToken)
    {
        var userName = request.UserName?.Trim() ?? string.Empty;
        var email = request.Email?.Trim() ?? string.Empty;
        var password = request.Password?.Trim() ?? string.Empty;
        var displayName = request.DisplayName?.Trim() ?? string.Empty;

        if (!IsValid(userName, email, password, displayName))
        {
            return Results.BadRequest(new { error = "Invalid registration payload." });
        }

        var normalizedUserName = userName.ToUpperInvariant();
        var normalizedEmail = email.ToUpperInvariant();

        if (await db.EndUsers.IgnoreQueryFilters()
                .AnyAsync(u => u.NormalizedUserName == normalizedUserName, cancellationToken))
        {
            return Results.Conflict(new { error = "Username already exists.", field = "userName" });
        }

        if (await db.EndUsers.IgnoreQueryFilters()
                .AnyAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken))
        {
            return Results.Conflict(new { error = "Email already exists.", field = "email" });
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
                db, normalizedUserName, normalizedEmail, cancellationToken);
        }

        return Results.Json(
            new EndUserRegisterResponse(user.Id, user.UserName, user.Email, user.DisplayName),
            statusCode: StatusCodes.Status201Created);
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

    private static IResult? TryMapEndUserUniqueViolationConflict(DbUpdateException ex)
    {
        var constraint = FindPostgresConstraintName(ex);
        if (constraint is null)
        {
            return null;
        }

        if (constraint.Contains("NormalizedUserName", StringComparison.OrdinalIgnoreCase))
        {
            return Results.Conflict(new { error = "Username already exists.", field = "userName" });
        }

        if (constraint.Contains("NormalizedEmail", StringComparison.OrdinalIgnoreCase))
        {
            return Results.Conflict(new { error = "Email already exists.", field = "email" });
        }

        return null;
    }

    private static async Task<IResult> ResolveEndUserUniqueViolationConflictAsync(
        AppDbContext db,
        string normalizedUserName,
        string normalizedEmail,
        CancellationToken cancellationToken)
    {
        if (await db.EndUsers.IgnoreQueryFilters()
                .AnyAsync(u => u.NormalizedUserName == normalizedUserName, cancellationToken))
        {
            return Results.Conflict(new { error = "Username already exists.", field = "userName" });
        }

        if (await db.EndUsers.IgnoreQueryFilters()
                .AnyAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken))
        {
            return Results.Conflict(new { error = "Email already exists.", field = "email" });
        }

        return Results.Conflict(new { error = "Username already exists.", field = "userName" });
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