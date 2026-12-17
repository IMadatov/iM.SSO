using FluentValidation;
using iM.SSO.Api.Auth;
using iM.SSO.Api.Features.Admin.Roles.CreateRole;
using iM.SSO.Api.Features.Admin.Roles.DeleteRole;
using iM.SSO.Api.Features.Admin.Roles.GetArchivedRole;
using iM.SSO.Api.Features.Admin.Roles.GetRole;
using iM.SSO.Api.Features.Admin.Roles.ListPermissionCatalog;
using iM.SSO.Api.Features.Admin.Roles.ListRoles;
using iM.SSO.Api.Features.Admin.Roles.PaginateArchivedRoles;
using iM.SSO.Api.Features.Admin.Roles.PaginateRoles;
using iM.SSO.Api.Features.Admin.Roles.RepairRole;
using iM.SSO.Api.Features.Admin.Roles.UpdateRole;
using iM.SSO.Api.Features.Auth.ForgotPassword;
using iM.SSO.Api.Features.Auth.Me;
using iM.SSO.Api.Features.Auth.Refresh;
using iM.SSO.Api.Features.Auth.ResetPassword;
using iM.SSO.Api.Features.Auth.SignIn;
using iM.SSO.Api.Features.Auth.SignInWithToken;
using iM.SSO.Api.Features.Auth.SignOut;
using iM.SSO.Api.Features.EndUsers.Register;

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
        return services;
    }
}
