using FluentValidation;
using iM.SSO.Shared.Auth;

namespace iM.SSO.Api.Features.Admin.Roles;

public sealed class RoleWriteValidator : AbstractValidator<RoleWriteRequest>
{
    public RoleWriteValidator()
    {
        RuleFor(x => x.Name)
            .Must(name => !string.IsNullOrWhiteSpace(name))
            .WithMessage("Name is required.");

        RuleForEach(x => x.Permissions)
            .Must(permission => !string.IsNullOrWhiteSpace(permission) && Permissions.IsKnown(permission))
            .WithMessage((_, permission) => $"Unknown permission: {permission}")
            .When(x => x.Permissions is not null);
    }
}
