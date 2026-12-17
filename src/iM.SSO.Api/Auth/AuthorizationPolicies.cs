using iM.SSO.Shared.Auth;
using Microsoft.AspNetCore.Authorization;

namespace iM.SSO.Api.Auth;

public static class AuthorizationPolicies
{
    public const string CanManageOperators = "CanManageOperators";
    public const string CanReadClients = "CanReadClients";
    public const string CanManageClients = "CanManageClients";
    public const string CanReadEvents = "CanReadEvents";
    public const string CanReadAdmins = "CanReadAdmins";
    public const string CanWriteAdmins = "CanWriteAdmins";
    public const string CanReadRoles = "CanReadRoles";
    public const string CanWriteRoles = "CanWriteRoles";

    public static void AddOperatorPolicies(AuthorizationOptions options)
    {
        options.AddPolicy(CanManageOperators, p => p.RequireAssertion(Has(Permissions.OperatorsManage)));
        options.AddPolicy(CanReadClients, p => p.RequireAssertion(Has(Permissions.ClientsRead)));
        options.AddPolicy(CanManageClients, p => p.RequireAssertion(Has(Permissions.ClientsManage)));
        options.AddPolicy(CanReadEvents, p => p.RequireAssertion(Has(Permissions.EventsRead)));
        options.AddPolicy(CanReadAdmins, p => p.RequireAssertion(Has(Permissions.AdminRead)));
        options.AddPolicy(CanWriteAdmins, p => p.RequireAssertion(Has(Permissions.AdminWrite)));
        options.AddPolicy(CanReadRoles, p => p.RequireAssertion(Has(Permissions.RoleRead)));
        options.AddPolicy(CanWriteRoles, p => p.RequireAssertion(Has(Permissions.RoleWrite)));
    }

    private static Func<AuthorizationHandlerContext, bool> Has(string permission) =>
        ctx =>
            ctx.User.HasClaim(Permissions.ClaimType, Permissions.All) ||
            ctx.User.HasClaim(Permissions.ClaimType, permission);
}
