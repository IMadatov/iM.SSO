using iM.SSO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace iM.SSO.Api.Features.Admin.Admins.ListAdmins;

public sealed class ListAdminsHandler(AppDbContext db)
{
    public async Task<AdminResponse[]> HandleAsync(CancellationToken cancellationToken)
    {
        var users = await AdminMappings.LoadUsersQuery(db, archive: false)
            .OrderBy(u => u.Email)
            .ToListAsync(cancellationToken);
        return users.Select(AdminMappings.ToResponse).ToArray();
    }
}