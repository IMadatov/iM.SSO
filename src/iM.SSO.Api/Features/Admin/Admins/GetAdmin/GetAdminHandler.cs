using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Admins.GetAdmin;

public sealed class GetAdminHandler(AppDbContext db)
{
    public async Task<AdminResponse?> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var user = await AdminMappings.LoadUsersQuery(db, archive: false)
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        return user is null ? null : AdminMappings.ToResponse(user);
    }
}