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
        var group = app.MapGroup("/api/auth").WithTags("Auth");

        group.MapPost("/sign-in", SignInAsync);
        group.MapPost("/refresh", RefreshAsync);
        group.MapPost("/sign-in-with-token", SignInWithTokenAsync);
        group.MapPost("/sign-out", SignOutAsync).AllowAnonymous();
        group.MapGet("/me", MeAsync).RequireAuthorization();
        group.MapPost("/forgot-password", ForgotPasswordAsync);
        group.MapPost("/reset-password", ResetPasswordAsync);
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

        return Results.Ok(new MeResponse(
            user.Id.ToString(),
            user.Email,
            user.DisplayName,
            Permissions.ForRole(user.Role).ToArray()));
    }

    private static IResult ForgotPasswordAsync([FromBody] ForgotPasswordRequest _) =>
        Results.Ok();

    private static IResult ResetPasswordAsync([FromBody] ResetPasswordRequest _) =>
        Results.StatusCode(StatusCodes.Status501NotImplemented);

    private static TokenResponse ToResponse(TokenPairResult pair) =>
        new(pair.AccessToken, pair.RefreshToken, pair.ExpiresIn);
}
