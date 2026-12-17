using iM.SSO.Infrastructure.Persistence;
using iM.SSO.Infrastructure.Persistence.Entities;
using iM.SSO.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Admins.AdminSecurity.SetAdminPassword;

public sealed class SetAdminPasswordHandler(
    AppDbContext db,
    IPasswordHasher<User> hasher,
    IOperatorTokenService tokens)
{
    public async Task<SuccessResponse?> HandleAsync(
        Guid id,
        SetPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        if (user is null)
        {
            return null;
        }

        user.PasswordHash = hasher.HashPassword(user, request.Password);
        user.UpdatedAt = DateTimeOffset.UtcNow;
        await tokens.RevokeAllSessionsForUserAsync(id, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return new SuccessResponse(true);
    }
}