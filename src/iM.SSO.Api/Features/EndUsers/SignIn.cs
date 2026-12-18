using System.Net;
using FluentValidation;
using iM.SSO.Api.Infrastructure;
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.EndUsers;

public sealed record EndUserSignInRequest(
    string? ClientId,
    string? Login,
    string? Password);

public sealed class EndUserSignInValidator : AbstractValidator<EndUserSignInRequest>
{
    private const string InvalidPayload = "Invalid sign-in payload.";

    public EndUserSignInValidator()
    {
        RuleFor(x => x).Custom((request, context) =>
        {
            var clientId = request.ClientId?.Trim() ?? string.Empty;
            var login = request.Login?.Trim() ?? string.Empty;
            var password = request.Password?.Trim() ?? string.Empty;

            if (clientId.Length is < 1 or > 128 || login.Length == 0 || password.Length == 0)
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

public sealed class EndUserSignInHandler(
    AppDbContext db,
    IPasswordHasher<EndUser> hasher)
{
    public async Task<EndUserSignInResponse?> HandleAsync(
        EndUserSignInRequest request,
        IPAddress? remoteIp,
        CancellationToken cancellationToken)
    {
        var clientId = request.ClientId?.Trim() ?? string.Empty;
        var normalizedLogin = (request.Login?.Trim() ?? string.Empty).ToUpperInvariant();
        var password = request.Password?.Trim() ?? string.Empty;

        var user = await db.EndUsers.FirstOrDefaultAsync(u => u.NormalizedUserName == normalizedLogin, cancellationToken)
                   ?? await db.EndUsers.FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedLogin, cancellationToken);
        if (user is null)
        {
            return null;
        }

        var failureReason = await GetFailureReasonAsync(user, clientId, password, cancellationToken);

        db.EndUserSignInLogs.Add(new EndUserSignInLog
        {
            Id = Guid.NewGuid(),
            OccurredAt = DateTimeOffset.UtcNow,
            EndUserId = user.Id,
            ClientId = clientId,
            IpAddress = FormatIp(remoteIp),
            Succeeded = failureReason is null,
            FailureReason = failureReason,
        });
        await db.SaveChangesAsync(cancellationToken);

        return failureReason is null
            ? new EndUserSignInResponse(user.Id, user.UserName, user.Email, user.DisplayName)
            : null;
    }

    private async Task<string?> GetFailureReasonAsync(
        EndUser user,
        string clientId,
        string password,
        CancellationToken cancellationToken)
    {
        if (!await db.ApplicationClients.AnyAsync(c => c.ClientId == clientId && c.IsEnabled, cancellationToken))
        {
            return "unknown_client";
        }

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
                "Checks an end-user's username or email and password for a registered client. Anonymous. " +
                "Returns id, username, email, and display name. Does not issue tokens. " +
                "400 if the payload is invalid. 401 with one generic error for every failed attempt.")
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
        var response = await handler.HandleAsync(request, httpContext.Connection.RemoteIpAddress, cancellationToken);
        return response is null
            ? Results.Json(new { error = "Invalid credentials." }, statusCode: StatusCodes.Status401Unauthorized)
            : Results.Ok(response);
    }
}
