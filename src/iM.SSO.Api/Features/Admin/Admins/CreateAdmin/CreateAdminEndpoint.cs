using iM.SSO.Api.Auth;
using iM.SSO.Api.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace iM.SSO.Api.Features.Admin.Admins.CreateAdmin;

public static class CreateAdminEndpoint
{
    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("/", HandleAsync)
            .WithName("CreateAdmin")
            .WithSummary("Create operator")
            .WithDescription(
                "Creates an operator with email, display name, password, and roleIds (multi-role). " +
                "Requires CanWriteAdmins. Password is hashed; never returned in responses.")
            .RequireAuthorization(AuthorizationPolicies.CanWriteAdmins)
            .AddEndpointFilter<ValidationEndpointFilter<AdminCreateRequest>>()
            .Produces<AdminResponse>();
    }

    private static async Task<IResult> HandleAsync(
        [FromBody] AdminCreateRequest request,
        CreateAdminHandler handler,
        CancellationToken cancellationToken)
    {
        var outcome = await handler.HandleAsync(request, cancellationToken);
        return outcome.Status switch
        {
            CreateAdminStatus.DuplicateEmail => Results.Conflict(new { error = "Email already exists." }),
            CreateAdminStatus.MissingRoles => Results.BadRequest(new { error = "One or more roles were not found." }),
            _ => Results.Ok(outcome.Admin),
        };
    }
}