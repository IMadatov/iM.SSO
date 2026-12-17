using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace iM.SSO.Api.Features.EndUsers.Register;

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
