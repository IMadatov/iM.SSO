using iM.SSO.Api.Common.Queryable;
using iM.SSO.Infrastructure.Persistence;

namespace iM.SSO.Api.Features.Admin.Admins.PaginateArchivedAdmins;

public sealed class PaginateArchivedAdminsHandler(AppDbContext db)
{
    public Task<TableQueryResponse<AdminResponse>> HandleAsync(
        TableQueryRequest body,
        CancellationToken cancellationToken) =>
        AdminMappings.PaginateAsync(body, db, archive: true, cancellationToken);
}