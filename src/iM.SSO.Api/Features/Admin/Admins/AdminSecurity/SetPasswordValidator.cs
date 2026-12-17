using FluentValidation;

namespace iM.SSO.Api.Features.Admin.Admins.AdminSecurity;

public sealed class SetPasswordValidator : AbstractValidator<SetPasswordRequest>
{
    public SetPasswordValidator()
    {
        RuleFor(x => x.Password)
            .Must(password => !string.IsNullOrWhiteSpace(password) && password.Length is >= 8 and <= 200)
            .WithMessage("Invalid password.");
    }
}