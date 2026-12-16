using System.Security.Claims;
using System.Text;
using iM.SSO.Api.Common.Caching;
using iM.SSO.Api.Common.Extensions;
using iM.SSO.Api.Common.Identity;
using iM.SSO.Api.Common.Persistence;
using iM.SSO.Api.Common.Persistence.Entities;
using iM.SSO.Api.Common.Persistence.Interceptors;
using iM.SSO.Api.Common.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Info.Title = "iM.SSO";
        document.Info.Version = "v1";
        document.Info.Description =
            """
            Department Single Sign-On admin API.

            **Auth:** JWT Bearer from `POST /api/auth/sign-in` (or refresh / sign-in-with-token).
            Call `GET /api/auth/me` for profile, roles, and effective permissions.

            **FE / agents:** Prefer regenerated clients from `openapi.json` (Orval under `src/iM.SSO.Web`).
            Operation `summary`/`description` and schema names are the contract — match DTO field names (camelCase JSON).
            """;
        return Task.CompletedTask;
    });
});

builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<AuditSaveChangesInterceptor>();
builder.Services.AddSingleton<IDbContextOptionsConfiguration<AppDbContext>, AuditInterceptorDbContextConfiguration>();

builder.AddNpgsqlDbContext<AppDbContext>("sso-db");

builder.AddRedisDistributedCache("redis");
builder.Services.AddHybridCache(options =>
{
    options.DefaultEntryOptions = new HybridCacheEntryOptions
    {
        Expiration = TimeSpan.FromMinutes(5),
        LocalCacheExpiration = TimeSpan.FromMinutes(2),
    };
});
builder.Services.AddSingleton<ICacheManager, CacheManager>();

builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddSingleton<IPasswordHasher<ApplicationClient>, PasswordHasher<ApplicationClient>>();
builder.Services.AddSingleton<IPasswordHasher<EndUser>, PasswordHasher<EndUser>>();
builder.Services.AddScoped<IPermissionResolver, PermissionResolver>();
builder.Services.AddScoped<IOperatorTokenService, OperatorTokenService>();

var jwt = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
if (string.IsNullOrWhiteSpace(jwt.SigningKey) || jwt.SigningKey.Length < 32)
{
    throw new InvalidOperationException("Jwt:SigningKey must be configured and at least 32 characters.");
}

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = "sub",
            RoleClaimType = ClaimTypes.Role,
        };
    });

builder.Services.AddAuthorization(AuthorizationPolicies.AddOperatorPolicies);

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy
            .SetIsOriginAllowed(static origin =>
            {
                if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri))
                {
                    return false;
                }

                return uri.Host is "localhost" or "127.0.0.1";
            })
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials());
});

var app = builder.Build();

await OperatorDbInitializer.InitializeAsync(app.Services);

app.MapDefaultEndpoints();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(options =>
    {
        options.WithTitle("iM.SSO");
        options.ProxyUrl = null;
    });
}

app.UseHttpsRedirection();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapEndpointGroups();

app.Run();

public partial class Program;
