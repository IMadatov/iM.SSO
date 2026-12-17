using FluentValidation;
using iM.SSO.Api.Auth;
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
        return services;
    }
}
