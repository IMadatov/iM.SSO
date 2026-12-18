using FluentValidation;
using iM.SSO.Api.Infrastructure;
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using iM.SSO.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.ClientExchange;

public sealed record ExchangeRequest(
    string? ClientId,
    string? ClientSecret,
    string? Code,
    string? RedirectUri);

public sealed class ExchangeValidator : AbstractValidator<ExchangeRequest>
{
    private const string InvalidPayload = "Invalid exchange payload.";

    public ExchangeValidator()
    {
        RuleFor(x => x).Custom((request, context) =>
        {
            var clientId = request.ClientId?.Trim() ?? string.Empty;
            var clientSecret = request.ClientSecret?.Trim() ?? string.Empty;
            var code = request.Code?.Trim() ?? string.Empty;
            var redirectUri = request.RedirectUri?.Trim() ?? string.Empty;

            if (clientId.Length is < 1 or > 128
                || clientSecret.Length is < 1 or > 256
                || code.Length is < 1 or > 128
                || redirectUri.Length is < 1 or > 2048)
            {
                context.AddFailure(InvalidPayload);
            }
        });
    }
}

public sealed record ExchangeResponse(
    Guid Id,
    string UserName,
    string Email,
    string DisplayName);

public enum ExchangeOutcome
{
    Exchanged,
    InvalidClient,
    InvalidCode,
}

public sealed record ExchangeResult(ExchangeOutcome Outcome, ExchangeResponse? Response = null);

public sealed class ExchangeHandler(AppDbContext db, IPasswordHasher<ApplicationClient> hasher)
{
    public async Task<ExchangeResult> HandleAsync(ExchangeRequest request, CancellationToken cancellationToken)
    {
        var clientId = request.ClientId!.Trim();
        var client = await db.ApplicationClients.AsNoTracking()
            .FirstOrDefaultAsync(c => c.ClientId == clientId && c.IsEnabled, cancellationToken);
        if (client is null
            || hasher.VerifyHashedPassword(client, client.ClientSecretHash, request.ClientSecret!.Trim())
                == PasswordVerificationResult.Failed)
        {
            return new ExchangeResult(ExchangeOutcome.InvalidClient);
        }

        var now = DateTimeOffset.UtcNow;
        var codeHash = TokenHasher.Hash(request.Code!.Trim());
        var code = await db.EndUserAuthorizationCodes
            .FirstOrDefaultAsync(c => c.CodeHash == codeHash, cancellationToken);
        if (code is null
            || code.ConsumedAt is not null
            || code.ExpiresAt <= now
            || code.ClientId != clientId
            || code.RedirectUri != request.RedirectUri!.Trim())
        {
            return new ExchangeResult(ExchangeOutcome.InvalidCode);
        }

        var user = await db.EndUsers.AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == code.EndUserId, cancellationToken);
        if (user is not { IsActive: true })
        {
            return new ExchangeResult(ExchangeOutcome.InvalidCode);
        }

        code.ConsumedAt = now;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new ExchangeResult(ExchangeOutcome.InvalidCode);
        }

        return new ExchangeResult(
            ExchangeOutcome.Exchanged,
            new ExchangeResponse(user.Id, user.UserName, user.Email, user.DisplayName));
    }
}

public static class ExchangeEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/exchange", HandleAsync)
            .WithName("ExchangeClientCode")
            .WithSummary("Exchange an authorization code for the end-user profile")
            .WithDescription(
                "Server-to-server. The client app sends its clientId and clientSecret, the code from its redirect, " +
                "and the same redirectUri used to get the code. Returns the end-user id, username, email, and " +
                "display name. Each code works once and expires 5 minutes after it is issued. " +
                "400 if the payload is invalid, or the code is unknown, expired, already used, issued to another " +
                "client or redirect URI, or the end-user is no longer active. 401 if the client is unknown, " +
                "disabled, or the secret is wrong.")
            .AllowAnonymous()
            .AddEndpointFilter<ValidationEndpointFilter<ExchangeRequest>>()
            .Produces<ExchangeResponse>()
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized);
    }

    private static async Task<IResult> HandleAsync(
        [FromBody] ExchangeRequest request,
        ExchangeHandler handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(request, cancellationToken);
        return result.Outcome switch
        {
            ExchangeOutcome.Exchanged => Results.Ok(result.Response),
            ExchangeOutcome.InvalidClient =>
                Results.Json(new { error = "Invalid client credentials." }, statusCode: StatusCodes.Status401Unauthorized),
            _ => Results.Json(new { error = "Invalid or expired code." }, statusCode: StatusCodes.Status400BadRequest),
        };
    }
}
