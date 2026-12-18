using System.Net;
using FluentValidation;
using iM.SSO.Api.Infrastructure;
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using iM.SSO.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.EndUsers;

public sealed record EndUserSignInRequest(
    string? Login,
    string? Password);

public sealed class EndUserSignInValidator : AbstractValidator<EndUserSignInRequest>
{
    private const string InvalidPayload = "Invalid sign-in payload.";

    public EndUserSignInValidator()
    {
        RuleFor(x => x).Custom((request, context) =>
        {
            if (string.IsNullOrWhiteSpace(request.Login) || string.IsNullOrWhiteSpace(request.Password))
            {
                context.AddFailure(InvalidPayload);
            }
        });
    }
}

public sealed record EndUserSignInResponse(
    Guid Id,
    string UserName,
    string Email,
    string DisplayName);

public sealed record EndUserSignInResult(
    EndUserSignInResponse Response,
    string SessionToken,
    DateTimeOffset SessionExpiresAt);

public sealed class EndUserSignInHandler(
    AppDbContext db,
    IPasswordHasher<EndUser> hasher)
{
    public async Task<EndUserSignInResult?> HandleAsync(
        EndUserSignInRequest request,
        IPAddress? remoteIp,
        CancellationToken cancellationToken)
    {
        var normalizedLogin = request.Login!.Trim().ToUpperInvariant();
        var password = request.Password!.Trim();

        var user = await db.EndUsers.FirstOrDefaultAsync(u => u.NormalizedUserName == normalizedLogin, cancellationToken)
                   ?? await db.EndUsers.FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedLogin, cancellationToken);
        if (user is null)
        {
            return null;
        }

        var failureReason = GetFailureReason(user, password);
        var now = DateTimeOffset.UtcNow;

        db.EndUserSignInLogs.Add(new EndUserSignInLog
        {
            Id = Guid.NewGuid(),
            OccurredAt = now,
            EndUserId = user.Id,
            IpAddress = FormatIp(remoteIp),
            Succeeded = failureReason is null,
            FailureReason = failureReason,
        });

        if (failureReason is not null)
        {
            await db.SaveChangesAsync(cancellationToken);
            return null;
        }

        var token = TokenHasher.GenerateOpaqueToken();
        var expiresAt = now + EndUserSessionCookie.Lifetime;
        db.EndUserSessions.Add(new EndUserSession
        {
            Id = Guid.NewGuid(),
            TokenHash = TokenHasher.Hash(token),
            EndUserId = user.Id,
            CreatedAt = now,
            ExpiresAt = expiresAt,
        });
        await db.SaveChangesAsync(cancellationToken);

        return new EndUserSignInResult(
            new EndUserSignInResponse(user.Id, user.UserName, user.Email, user.DisplayName),
            token,
            expiresAt);
    }

    private string? GetFailureReason(EndUser user, string password)
    {
        if (!user.IsActive)
        {
            return "inactive";
        }

        return hasher.VerifyHashedPassword(user, user.PasswordHash, password) == PasswordVerificationResult.Failed
            ? "bad_password"
            : null;
    }

    private static string FormatIp(IPAddress? ip)
    {
        if (ip is null)
        {
            return "unknown";
        }

        var address = ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip;

        // A link-local IPv6 scope suffix ("%12") can overflow the 45-char column.
        return new IPAddress(address.GetAddressBytes()).ToString();
    }
}

public static class EndUserSignInEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/sign-in", HandleAsync)
            .WithName("SignInEndUser")
            .WithSummary("End-user sign-in with username or email")
            .WithDescription(
                "Signs an end-user in to the SSO with username or email and password. Anonymous. " +
                "Returns id, username, email, and display name, and sets the HttpOnly imsso_session cookie " +
                "(8 hours) used by /generate. 400 if the payload is invalid. " +
                "401 with one generic error for every failed attempt.")
            .AllowAnonymous()
            .AddEndpointFilter<ValidationEndpointFilter<EndUserSignInRequest>>()
            .Produces<EndUserSignInResponse>()
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized);
    }

    private static async Task<IResult> HandleAsync(
        [FromBody] EndUserSignInRequest request,
        EndUserSignInHandler handler,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(request, httpContext.Connection.RemoteIpAddress, cancellationToken);
        if (result is null)
        {
            return Results.Json(new { error = "Invalid credentials." }, statusCode: StatusCodes.Status401Unauthorized);
        }

        EndUserSessionCookie.Append(httpContext.Response, result.SessionToken, result.SessionExpiresAt);
        return Results.Ok(result.Response);
    }
}
