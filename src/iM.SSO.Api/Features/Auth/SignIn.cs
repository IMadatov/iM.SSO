using FluentValidation;
using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using iM.SSO.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using iM.SSO.Api.Infrastructure;

namespace iM.SSO.Api.Features.Auth;

public sealed record SignInRequest(string Email, string Password);

public sealed class SignInValidator : AbstractValidator<SignInRequest>
{
}

public sealed class SignInHandler(
    AppDbContext db,
    IPasswordHasher<User> hasher,
    IOperatorTokenService tokens)
{
    public async Task<TokenResponse?> HandleAsync(SignInRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
        {
            return null;
        }

        var normalized = request.Email.Trim().ToUpperInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalized, cancellationToken);
        if (user is null || !user.IsActive)
        {
            return null;
        }

        var verify = hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verify == PasswordVerificationResult.Failed)
        {
            return null;
        }

        user.LastLoginAt = DateTimeOffset.UtcNow;
        user.UpdatedAt = user.LastLoginAt.Value;
        await db.SaveChangesAsync(cancellationToken);

        var pair = await tokens.IssueAsync(user, cancellationToken: cancellationToken);
        return AuthMappings.ToResponse(pair);
    }
}

public static class SignInEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/sign-in", HandleAsync)
            .WithName("SignIn")
            .WithSummary("Operator email/password sign-in")
            .WithDescription(
                "Authenticates an operator with email and password. Returns access + refresh tokens only. " +
                "Call Me for profile, roles, and permissions. 401 if credentials are invalid or the user is blocked.")
            .AddEndpointFilter<ValidationEndpointFilter<SignInRequest>>()
            .Produces<TokenResponse>()
            .Produces(StatusCodes.Status401Unauthorized);
    }

    private static async Task<IResult> HandleAsync(
        SignInRequest request,
        SignInHandler handler,
        CancellationToken cancellationToken)
    {
        var response = await handler.HandleAsync(request, cancellationToken);
        return response is null ? Results.Unauthorized() : Results.Ok(response);
    }
}
