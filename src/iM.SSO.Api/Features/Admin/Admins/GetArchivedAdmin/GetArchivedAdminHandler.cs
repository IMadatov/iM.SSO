using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Admins.GetArchivedAdmin;

public sealed class GetArchivedAdminHandler(AppDbContext db)
{
    public async Task<AdminResponse?> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var user = await AdminMappings.LoadUsersQuery(db, archive: true)
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        return user is null ? null : AdminMappings.ToResponse(user);
    }
}