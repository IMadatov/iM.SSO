using Microsoft.AspNetCore.Authorization;

namespace iM.SSO.Api.Common.Identity;

public static class AuthorizationPolicies
{
    public const string CanManageOperators = "CanManageOperators";
    public const string CanManageClients = "CanManageClients";
    public const string CanReadEvents = "CanReadEvents";

    public static void AddOperatorPolicies(AuthorizationOptions options)
    {
        options.AddPolicy(CanManageOperators, p => p.RequireAssertion(Has(Permissions.OperatorsManage)));
        options.AddPolicy(CanManageClients, p => p.RequireAssertion(Has(Permissions.ClientsManage)));
        options.AddPolicy(CanReadEvents, p => p.RequireAssertion(Has(Permissions.EventsRead)));
    }

    private static Func<AuthorizationHandlerContext, bool> Has(string permission) =>
        ctx =>
            ctx.User.HasClaim(Permissions.ClaimType, Permissions.All) ||
            ctx.User.HasClaim(Permissions.ClaimType, permission);
}
