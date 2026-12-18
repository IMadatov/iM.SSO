using FluentValidation;
using iM.SSO.Api.Auth;
using iM.SSO.Api.Features.Admin.Admins;
using iM.SSO.Api.Features.Admin.Clients;
using iM.SSO.Api.Features.Admin.Roles;
using iM.SSO.Api.Features.Auth;
using iM.SSO.Api.Features.ClientExchange;
using iM.SSO.Api.Features.EndUsers;

namespace iM.SSO.Api.Extensions;

public static class FeatureServiceExtensions
{
    public static IServiceCollection AddApiFeatures(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<CurrentUserAccessor>();
        services.AddValidatorsFromAssemblyContaining<Program>();
        services.AddScoped<SignInHandler>();
        services.AddScoped<RefreshHandler>();
        services.AddScoped<SignInWithTokenHandler>();
        services.AddScoped<SignOutHandler>();
        services.AddScoped<MeHandler>();
        services.AddScoped<ForgotPasswordHandler>();
        services.AddScoped<ResetPasswordHandler>();
        services.AddScoped<RegisterHandler>();
        services.AddScoped<EndUserSignInHandler>();
        services.AddScoped<EndUserGenerateHandler>();
        services.AddScoped<EndUserSignOutHandler>();
        services.AddScoped<EndUserMeHandler>();
        services.AddScoped<ExchangeHandler>();
        services.AddScoped<ListRolesHandler>();
        services.AddScoped<PaginateRolesHandler>();
        services.AddScoped<PaginateArchivedRolesHandler>();
        services.AddScoped<GetRoleHandler>();
        services.AddScoped<GetArchivedRoleHandler>();
        services.AddScoped<CreateRoleHandler>();
        services.AddScoped<UpdateRoleHandler>();
        services.AddScoped<DeleteRoleHandler>();
        services.AddScoped<RepairRoleHandler>();
        services.AddScoped<ListPermissionCatalogHandler>();
        services.AddScoped<ListAdminsHandler>();
        services.AddScoped<PaginateAdminsHandler>();
        services.AddScoped<PaginateArchivedAdminsHandler>();
        services.AddScoped<GetAdminHandler>();
        services.AddScoped<GetArchivedAdminHandler>();
        services.AddScoped<CreateAdminHandler>();
        services.AddScoped<UpdateAdminHandler>();
        services.AddScoped<DeleteAdminHandler>();
        services.AddScoped<RepairAdminHandler>();
        services.AddScoped<SetAdminBlockedHandler>();
        services.AddScoped<SetAdminRolesHandler>();
        services.AddScoped<SetAdminPasswordHandler>();
        services.AddScoped<ListAdminSessionsHandler>();
        services.AddScoped<RevokeAdminSessionsHandler>();
        services.AddScoped<RevokeAdminSessionHandler>();
        services.AddScoped<ListClientsHandler>();
        services.AddScoped<PaginateClientsHandler>();
        services.AddScoped<PaginateArchivedClientsHandler>();
        services.AddScoped<GetClientHandler>();
        services.AddScoped<GetArchivedClientHandler>();
        services.AddScoped<CreateClientHandler>();
        services.AddScoped<UpdateClientHandler>();
        services.AddScoped<DeleteClientHandler>();
        services.AddScoped<RepairClientHandler>();
        services.AddScoped<RotateClientSecretHandler>();
        return services;
    }
}
