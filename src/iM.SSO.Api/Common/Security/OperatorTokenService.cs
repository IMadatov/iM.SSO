using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using iM.SSO.Api.Common.Identity;
using iM.SSO.Api.Common.Persistence;
using iM.SSO.Api.Common.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace iM.SSO.Api.Common.Security;

public sealed class OperatorTokenService(
    AppDbContext db,
    IOptions<JwtOptions> jwtOptions) : IOperatorTokenService
{
    public const string SessionIdClaim = "sid";

    private readonly JwtOptions _jwt = jwtOptions.Value;

    public Task<TokenPairResult> IssueAsync(
        User user,
        Guid? sessionId = null,
        CancellationToken cancellationToken = default) =>
        IssueCoreAsync(user, sessionId ?? Guid.NewGuid(), replaceSessionRefresh: false, cancellationToken);

    public async Task<TokenPairResult?> RotateAsync(
        string refreshToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return null;
        }

        var hash = TokenHasher.Hash(refreshToken);
        var now = DateTimeOffset.UtcNow;
        var existing = await db.OperatorRefreshTokens
            .FirstOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);

        if (existing is null || !existing.IsActive(now))
        {
            return null;
        }

        var user = await db.Users.FirstOrDefaultAsync(
            u => u.Id == existing.UserId && u.IsActive,
            cancellationToken);
        if (user is null)
        {
            return null;
        }

        existing.RevokedAt = now;
        existing.UpdatedAt = now;

        var expires = now.AddMinutes(_jwt.AccessTokenMinutes);
        var accessToken = CreateAccessToken(user, existing.SessionId, now, expires);
        var refreshPlain = TokenHasher.GenerateRefreshToken();
        var replacement = new OperatorRefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            SessionId = existing.SessionId,
            TokenHash = TokenHasher.Hash(refreshPlain),
            ExpiresAt = now.AddDays(_jwt.RefreshTokenDays),
            CreatedAt = now,
            UpdatedAt = now,
        };
        existing.ReplacedByTokenId = replacement.Id;
        db.OperatorRefreshTokens.Add(replacement);
        await db.SaveChangesAsync(cancellationToken);

        return new TokenPairResult
        {
            AccessToken = accessToken,
            RefreshToken = refreshPlain,
            ExpiresIn = _jwt.AccessTokenMinutes * 60,
        };
    }

    public async Task<TokenPairResult?> ReissueFromAccessAsync(
        string accessToken,
        CancellationToken cancellationToken = default)
    {
        var principal = ValidateAccessToken(accessToken, validateLifetime: false);
        if (principal is null)
        {
            return null;
        }

        var sidValue = principal.FindFirstValue(SessionIdClaim);
        var sub = principal.FindFirstValue(JwtRegisteredClaimNames.Sub)
                  ?? principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (sidValue is null || sub is null
            || !Guid.TryParse(sidValue, out var sid)
            || !Guid.TryParse(sub, out var userId))
        {
            return null;
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.IsActive, cancellationToken);
        if (user is null)
        {
            return null;
        }

        var now = DateTimeOffset.UtcNow;
        var hasSession = await db.OperatorRefreshTokens.AnyAsync(
            t => t.SessionId == sid && t.UserId == userId && t.RevokedAt == null && t.ExpiresAt > now,
            cancellationToken);
        if (!hasSession)
        {
            return null;
        }

        return await IssueCoreAsync(user, sid, replaceSessionRefresh: true, cancellationToken);
    }

    public async Task<bool> RevokeSessionAsync(string accessToken, CancellationToken cancellationToken = default)
    {
        var principal = ValidateAccessToken(accessToken, validateLifetime: false);
        if (principal is null)
        {
            return false;
        }

        var sidValue = principal.FindFirstValue(SessionIdClaim);
        if (sidValue is null || !Guid.TryParse(sidValue, out var sid))
        {
            return false;
        }

        var now = DateTimeOffset.UtcNow;
        var tokens = await db.OperatorRefreshTokens
            .Where(t => t.SessionId == sid && t.RevokedAt == null)
            .ToListAsync(cancellationToken);

        if (tokens.Count == 0)
        {
            return false;
        }

        foreach (var token in tokens)
        {
            token.RevokedAt = now;
            token.UpdatedAt = now;
        }

        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task<TokenPairResult> IssueCoreAsync(
        User user,
        Guid sessionId,
        bool replaceSessionRefresh,
        CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;

        if (replaceSessionRefresh)
        {
            var active = await db.OperatorRefreshTokens
                .Where(t => t.SessionId == sessionId && t.RevokedAt == null)
                .ToListAsync(cancellationToken);
            foreach (var token in active)
            {
                token.RevokedAt = now;
                token.UpdatedAt = now;
            }
        }

        var expires = now.AddMinutes(_jwt.AccessTokenMinutes);
        var accessToken = CreateAccessToken(user, sessionId, now, expires);
        var refreshPlain = TokenHasher.GenerateRefreshToken();
        var refreshEntity = new OperatorRefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            SessionId = sessionId,
            TokenHash = TokenHasher.Hash(refreshPlain),
            ExpiresAt = now.AddDays(_jwt.RefreshTokenDays),
            CreatedAt = now,
            UpdatedAt = now,
        };

        db.OperatorRefreshTokens.Add(refreshEntity);
        await db.SaveChangesAsync(cancellationToken);

        return new TokenPairResult
        {
            AccessToken = accessToken,
            RefreshToken = refreshPlain,
            ExpiresIn = _jwt.AccessTokenMinutes * 60,
        };
    }

    private string CreateAccessToken(User user, Guid sessionId, DateTimeOffset now, DateTimeOffset expires)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new("name", user.DisplayName),
            new("role", user.Role),
            new(ClaimTypes.Role, user.Role),
            new(SessionIdClaim, sessionId.ToString()),
            new("typ", "admin"),
        };

        foreach (var permission in Permissions.ForRole(user.Role))
        {
            claims.Add(new Claim(Permissions.ClaimType, permission));
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwt.SigningKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: _jwt.Issuer,
            audience: _jwt.Audience,
            claims: claims,
            notBefore: now.UtcDateTime,
            expires: expires.UtcDateTime,
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private ClaimsPrincipal? ValidateAccessToken(string accessToken, bool validateLifetime)
    {
        if (string.IsNullOrWhiteSpace(accessToken))
        {
            return null;
        }

        var parameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = _jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = _jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwt.SigningKey)),
            ValidateLifetime = validateLifetime,
            ClockSkew = TimeSpan.FromMinutes(1),
        };

        try
        {
            return new JwtSecurityTokenHandler().ValidateToken(accessToken, parameters, out _);
        }
        catch
        {
            return null;
        }
    }
}
