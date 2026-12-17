using FluentValidation;

namespace iM.SSO.Api.Features.Admin.Admins;

public sealed class AdminCreateValidator : AbstractValidator<AdminCreateRequest>
{
    public AdminCreateValidator()
    {
        RuleFor(x => x)
            .Must(x =>
                !string.IsNullOrWhiteSpace(x.Email)
                && !string.IsNullOrWhiteSpace(x.Name)
                && !string.IsNullOrWhiteSpace(x.Password)
                && x.Password.Length is >= 8 and <= 200
                && x.Name.Trim().Length <= 120)
            .WithMessage("Invalid admin payload.");
    }
}