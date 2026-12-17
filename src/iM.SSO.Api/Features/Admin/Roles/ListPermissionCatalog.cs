using iM.SSO.Shared.Auth;
using iM.SSO.Api.Auth;

namespace iM.SSO.Api.Features.Admin.Roles;

public sealed class ListPermissionCatalogHandler
{
    public IReadOnlyList<PermissionGroup> Handle() => Permissions.CatalogGroups();
}

public static class ListPermissionCatalogEndpoint
{
    public static void Map(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/admin/permissions", Handle)
            .WithName("ListPermissionCatalog")
            .WithSummary("Permission catalog for role editors")
            .WithDescription(
                "Returns grouped permission keys (code catalog) used when creating/updating roles. " +
                "Not stored per-tenant — fixed product catalog. Requires CanReadRoles.")
            .WithTags("AdminRoles")
            .RequireAuthorization(AuthorizationPolicies.CanReadRoles)
            .Produces<PermissionGroup[]>();
    }

    private static IResult Handle(ListPermissionCatalogHandler handler) =>
        Results.Ok(handler.Handle());
}
