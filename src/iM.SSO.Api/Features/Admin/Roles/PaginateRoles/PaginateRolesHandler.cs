using iM.SSO.Api.Common.Queryable;
using iM.SSO.Infrastructure.Persistence;

namespace iM.SSO.Api.Features.Admin.Roles.PaginateRoles;

public sealed class PaginateRolesHandler(AppDbContext db)
{
    public Task<TableQueryResponse<RoleResponse>> HandleAsync(
        TableQueryRequest body,
        CancellationToken cancellationToken) =>
        RoleMappings.PaginateAsync(body, db, archive: false, cancellationToken);
}
