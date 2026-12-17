using iM.SSO.Api.Common.Queryable;
using iM.SSO.Infrastructure.Persistence;

namespace iM.SSO.Api.Features.Admin.Roles.PaginateArchivedRoles;

public sealed class PaginateArchivedRolesHandler(AppDbContext db)
{
    public Task<TableQueryResponse<RoleResponse>> HandleAsync(
        TableQueryRequest body,
        CancellationToken cancellationToken) =>
        RoleMappings.PaginateAsync(body, db, archive: true, cancellationToken);
}
