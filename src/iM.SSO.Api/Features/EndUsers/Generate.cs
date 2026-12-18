using FluentValidation;
using iM.SSO.Api.Infrastructure;
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using iM.SSO.Infrastructure.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.EndUsers;

public sealed record EndUserGenerateRequest(
    string? ClientId,
    string? RedirectUri,
    string? State = null);

public sealed class EndUserGenerateValidator : AbstractValidator<EndUserGenerateRequest>
{
    private const string InvalidPayload = "Invalid generate payload.";

    public EndUserGenerateValidator()
    {
        RuleFor(x => x).Custom((request, context) =>
        {
            var clientId = request.ClientId?.Trim() ?? string.Empty;
            var redirectUri = request.RedirectUri?.Trim() ?? string.Empty;

            if (clientId.Length is < 1 or > 128
                || redirectUri.Length is < 1 or > 2048
                || request.State?.Length > 512)
            {
                context.AddFailure(InvalidPayload);
            }
        });
    }
}

public sealed record EndUserGenerateResponse(string RedirectUrl);

public enum EndUserGenerateOutcome
{
    Issued,
    NotSignedIn,
    InvalidClient,
}

public sealed record EndUserGenerateResult(EndUserGenerateOutcome Outcome, string? RedirectUrl = null);

public sealed class EndUserGenerateHandler(AppDbContext db)
{
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(5);

    public async Task<EndUserGenerateResult> HandleAsync(
        EndUserGenerateRequest request,
        string? sessionToken,
        CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var user = await FindSignedInUserAsync(sessionToken, now, cancellationToken);
        if (user is null)
        {
            return new EndUserGenerateResult(EndUserGenerateOutcome.NotSignedIn);
        }

        var clientId = request.ClientId!.Trim();
        var redirectUri = request.RedirectUri!.Trim();
        var client = await db.ApplicationClients.AsNoTracking()
            .FirstOrDefaultAsync(c => c.ClientId == clientId && c.IsEnabled, cancellationToken);
        if (client is null || !client.RedirectUris.Contains(redirectUri, StringComparer.Ordinal))
        {
            return new EndUserGenerateResult(EndUserGenerateOutcome.InvalidClient);
        }

        var code = TokenHasher.GenerateOpaqueToken();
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
        await db.SaveChangesAsync(cancellationToken);

        return new EndUserGenerateResult(
            EndUserGenerateOutcome.Issued,
            BuildRedirectUrl(redirectUri, code, request.State));
    }

    private async Task<EndUser?> FindSignedInUserAsync(string? sessionToken, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (sessionToken is null)
        {
            return null;
        }

        var tokenHash = TokenHasher.Hash(sessionToken);
        var session = await db.EndUserSessions.AsNoTracking()
            .FirstOrDefaultAsync(s => s.TokenHash == tokenHash, cancellationToken);
        if (session is null || !session.IsActive(now))
        {
            return null;
        }

        var user = await db.EndUsers.AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == session.EndUserId, cancellationToken);
        return user is { IsActive: true } ? user : null;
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
}

public static class EndUserGenerateEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/generate", HandleAsync)
            .WithName("GenerateEndUserCode")
            .WithSummary("Generate an authorization code for a client application")
            .WithDescription(
                "Requires the imsso_session cookie from /sign-in; no password. Checks that the client is registered " +
                "and enabled and that redirectUri exactly matches a registered redirect URI. Returns redirectUrl " +
                "carrying a single-use 5-minute authorization code and the optional state. " +
                "400 if the payload, client, or redirect URI is invalid. 401 if not signed in.")
            .AllowAnonymous()
            .AddEndpointFilter<ValidationEndpointFilter<EndUserGenerateRequest>>()
            .Produces<EndUserGenerateResponse>()
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized);
    }

    private static async Task<IResult> HandleAsync(
        [FromBody] EndUserGenerateRequest request,
        EndUserGenerateHandler handler,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(request, EndUserSessionCookie.Read(httpContext.Request), cancellationToken);
        return result.Outcome switch
        {
            EndUserGenerateOutcome.Issued => Results.Ok(new EndUserGenerateResponse(result.RedirectUrl!)),
            EndUserGenerateOutcome.NotSignedIn =>
                Results.Json(new { error = "Not signed in." }, statusCode: StatusCodes.Status401Unauthorized),
            _ => Results.Json(new { error = "Invalid client or redirect URI." }, statusCode: StatusCodes.Status400BadRequest),
        };
    }
}
