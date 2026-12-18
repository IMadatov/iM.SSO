using System.Net;
using System.Text.Json.Serialization;
using FluentValidation;
using iM.SSO.Api.Infrastructure;
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using iM.SSO.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.EndUsers;

public sealed record EndUserSignInRequest(
    string? Login,
    string? Password,
    string? ClientId = null,
    string? RedirectUri = null,
    string? State = null);

public sealed class EndUserSignInValidator : AbstractValidator<EndUserSignInRequest>
{
    private const string InvalidPayload = "Invalid sign-in payload.";

    public EndUserSignInValidator()
    {
        RuleFor(x => x).Custom((request, context) =>
        {
            var login = request.Login?.Trim() ?? string.Empty;
            var password = request.Password?.Trim() ?? string.Empty;
            var clientId = request.ClientId?.Trim() ?? string.Empty;
            var redirectUri = request.RedirectUri?.Trim() ?? string.Empty;
            var state = request.State ?? string.Empty;
            var hasClient = clientId.Length > 0;

            if (login.Length == 0
                || password.Length == 0
                || clientId.Length > 128
                || redirectUri.Length > 2048
                || state.Length > 512
                || hasClient != (redirectUri.Length > 0)
                || (state.Length > 0 && !hasClient))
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
    string DisplayName,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? RedirectUrl = null);

public sealed class EndUserSignInHandler(
    AppDbContext db,
    IPasswordHasher<EndUser> hasher)
{
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(5);

    public async Task<EndUserSignInResponse?> HandleAsync(
        EndUserSignInRequest request,
        IPAddress? remoteIp,
        CancellationToken cancellationToken)
    {
        var normalizedLogin = (request.Login?.Trim() ?? string.Empty).ToUpperInvariant();
        var password = request.Password?.Trim() ?? string.Empty;
        var clientId = request.ClientId?.Trim() ?? string.Empty;
        var redirectUri = request.RedirectUri?.Trim() ?? string.Empty;
        var hasClient = clientId.Length > 0;

        var user = await db.EndUsers.FirstOrDefaultAsync(u => u.NormalizedUserName == normalizedLogin, cancellationToken)
                   ?? await db.EndUsers.FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedLogin, cancellationToken);
        if (user is null)
        {
            return null;
        }

        var failureReason = await GetFailureReasonAsync(user, clientId, redirectUri, password, cancellationToken);
        var now = DateTimeOffset.UtcNow;

        db.EndUserSignInLogs.Add(new EndUserSignInLog
        {
            Id = Guid.NewGuid(),
            OccurredAt = now,
            EndUserId = user.Id,
            ClientId = hasClient ? clientId : null,
            IpAddress = FormatIp(remoteIp),
            Succeeded = failureReason is null,
            FailureReason = failureReason,
        });

        string? redirectUrl = null;
        if (failureReason is null && hasClient)
        {
            var code = TokenHasher.GenerateAuthorizationCode();
            db.EndUserAuthorizationCodes.Add(new EndUserAuthorizationCode
            {
                Id = Guid.NewGuid(),
                CodeHash = TokenHasher.Hash(code),
                EndUserId = user.Id,
                ClientId = clientId,
                RedirectUri = redirectUri,
                CreatedAt = now,
                ExpiresAt = now + CodeLifetime,
            });
            redirectUrl = BuildRedirectUrl(redirectUri, code, request.State);
        }

        await db.SaveChangesAsync(cancellationToken);

        return failureReason is null
            ? new EndUserSignInResponse(user.Id, user.UserName, user.Email, user.DisplayName, redirectUrl)
            : null;
    }

    private async Task<string?> GetFailureReasonAsync(
        EndUser user,
        string clientId,
        string redirectUri,
        string password,
        CancellationToken cancellationToken)
    {
        if (clientId.Length > 0)
        {
            var client = await db.ApplicationClients.AsNoTracking()
                .FirstOrDefaultAsync(c => c.ClientId == clientId && c.IsEnabled, cancellationToken);
            if (client is null)
            {
                return "unknown_client";
            }

            if (!client.RedirectUris.Contains(redirectUri, StringComparer.Ordinal))
            {
                return "invalid_redirect_uri";
            }
        }

        if (!user.IsActive)
        {
            return "inactive";
        }

        return hasher.VerifyHashedPassword(user, user.PasswordHash, password) == PasswordVerificationResult.Failed
            ? "bad_password"
            : null;
    }

    private static string BuildRedirectUrl(string redirectUri, string code, string? state)
    {
        var query = new Dictionary<string, string?> { ["code"] = code };
        if (!string.IsNullOrEmpty(state))
        {
            query["state"] = state;
        }

        return QueryHelpers.AddQueryString(redirectUri, query);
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
                "Checks an end-user's username or email and password. Anonymous. " +
                "Without clientId, returns id, username, email, and display name. " +
                "With clientId and a registered redirectUri, also returns redirectUrl carrying a single-use " +
                "5-minute authorization code and the optional state. Does not issue tokens. " +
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
