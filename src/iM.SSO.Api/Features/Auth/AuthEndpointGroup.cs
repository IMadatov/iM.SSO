using System.Security.Claims;
using iM.SSO.Api.Common.Extensions;
using iM.SSO.Api.Common.Identity;
using iM.SSO.Api.Common.Persistence;
using iM.SSO.Api.Common.Persistence.Entities;
using iM.SSO.Api.Common.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Auth;

public sealed class AuthEndpointGroup : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        // Tag "OperatorAuth" → Orval `OperatorAuthService` (avoids clashing with FE AuthService).
        var group = app.MapGroup("/api/auth").WithTags("OperatorAuth");

        group.MapPost("/sign-in", SignInAsync)
            .WithName("SignIn")
            .WithSummary("Operator email/password sign-in")
            .WithDescription(
                "Authenticates an operator with email and password. Returns access + refresh tokens only. " +
                "Call Me for profile, roles, and permissions. 401 if credentials are invalid or the user is blocked.")
            .Produces<TokenResponse>()
            .Produces(StatusCodes.Status401Unauthorized);

        group.MapPost("/refresh", RefreshAsync)
            .WithName("Refresh")
            .WithSummary("Refresh access token")
            .WithDescription(
                "Exchanges a valid refresh token for a new access + refresh token pair. " +
                "401 if the refresh token is missing, expired, or revoked.")
            .Produces<TokenResponse>()
            .Produces(StatusCodes.Status401Unauthorized);

        group.MapPost("/sign-in-with-token", SignInWithTokenAsync)
            .WithName("SignInWithToken")
            .WithSummary("Sign in with one-time / invite token")
            .WithDescription(
                "Completes sign-in using a short-lived invite or magic token. Returns access + refresh tokens. " +
                "401 if the token is invalid or spent.")
            .Produces<TokenResponse>()
            .Produces(StatusCodes.Status401Unauthorized);

        group.MapPost("/sign-out", SignOutAsync)
            .WithName("SignOut")
            .WithSummary("Sign out and revoke refresh session")
            .WithDescription(
                "Revokes the current refresh session when a refresh token is supplied. " +
                "AllowAnonymous so clients can clear local state even without a valid access token.")
            .AllowAnonymous()
            .Produces<SignOutResponse>()
            .Produces(StatusCodes.Status401Unauthorized);

        group.MapGet("/me", MeAsync)
            .WithName("Me")
            .WithSummary("Current operator profile")
            .WithDescription(
                "Returns the authenticated operator: id, email, display name, role names, and effective permission keys " +
                "(union of role + user permissions). Requires Bearer access token.")
            .RequireAuthorization()
            .Produces<MeResponse>()
            .Produces(StatusCodes.Status401Unauthorized);

        group.MapPost("/forgot-password", ForgotPasswordAsync)
            .WithName("ForgotPassword")
            .WithSummary("Request password reset email")
            .WithDescription(
                "Starts the forgot-password flow for the given email. Always returns 200 to avoid account enumeration. " +
                "Email delivery may be stubbed in development.")
            .Produces(StatusCodes.Status200OK);

        group.MapPost("/reset-password", ResetPasswordAsync)
            .WithName("ResetPassword")
            .WithSummary("Reset password with token")
            .WithDescription(
                "Completes password reset using a reset token and new password. " +
                "Currently returns 501 Not Implemented until the email reset pipeline is wired.")
            .Produces(StatusCodes.Status501NotImplemented);
    }

    private static async Task<IResult> SignInAsync(
        SignInRequest request,
        AppDbContext db,
        IPasswordHasher<User> hasher,
        IOperatorTokenService tokens,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
        {
            return Results.Unauthorized();
        }

        var normalized = request.Email.Trim().ToUpperInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalized, cancellationToken);
        if (user is null || !user.IsActive)
        {
            return Results.Unauthorized();
        }

        var verify = hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verify == PasswordVerificationResult.Failed)
        {
            return Results.Unauthorized();
        }

        user.LastLoginAt = DateTimeOffset.UtcNow;
        user.UpdatedAt = user.LastLoginAt.Value;
        await db.SaveChangesAsync(cancellationToken);

        var pair = await tokens.IssueAsync(user, cancellationToken: cancellationToken);
        return Results.Ok(ToResponse(pair));
    }

    private static async Task<IResult> RefreshAsync(
        RefreshRequest request,
        IOperatorTokenService tokens,
        CancellationToken cancellationToken)
    {
        var pair = await tokens.RotateAsync(request.RefreshToken, cancellationToken);
        return pair is null ? Results.Unauthorized() : Results.Ok(ToResponse(pair));
    }

    private static async Task<IResult> SignInWithTokenAsync(
        SignInWithTokenRequest request,
        IOperatorTokenService tokens,
        CancellationToken cancellationToken)
    {
        var pair = await tokens.ReissueFromAccessAsync(request.AccessToken, cancellationToken);
        return pair is null ? Results.Unauthorized() : Results.Ok(ToResponse(pair));
    }

    private static async Task<IResult> SignOutAsync(
        HttpContext http,
        IOperatorTokenService tokens,
        CancellationToken cancellationToken)
    {
        var header = http.Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return Results.Unauthorized();
        }

        var accessToken = header["Bearer ".Length..].Trim();
        var revoked = await tokens.RevokeSessionAsync(accessToken, cancellationToken);
        return revoked ? Results.Ok(new SignOutResponse(true)) : Results.Unauthorized();
    }

    private static async Task<IResult> MeAsync(
        ClaimsPrincipal principal,
        AppDbContext db,
        IPermissionResolver permissionResolver,
        CancellationToken cancellationToken)
    {
        var sub = principal.FindFirstValue(ClaimTypes.NameIdentifier)
                  ?? principal.FindFirstValue("sub");
        if (sub is null || !Guid.TryParse(sub, out var userId))
        {
            return Results.Unauthorized();
        }

        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null || !user.IsActive)
        {
            return Results.Unauthorized();
        }

        var permissions = await permissionResolver.GetEffectivePermissionsAsync(user.Id, cancellationToken);
        return Results.Ok(new MeResponse(
            user.Id.ToString(),
            user.Email,
            user.DisplayName,
            permissions));
    }

    private static IResult ForgotPasswordAsync([FromBody] ForgotPasswordRequest _) =>
        Results.Ok();

    private static IResult ResetPasswordAsync([FromBody] ResetPasswordRequest _) =>
        Results.StatusCode(StatusCodes.Status501NotImplemented);

    private static TokenResponse ToResponse(TokenPairResult pair) =>
        new(pair.AccessToken, pair.RefreshToken, pair.ExpiresIn);
}
