using FluentValidation;

namespace iM.SSO.Api.Features.EndUsers.Register;

public sealed class RegisterValidator : AbstractValidator<RegisterRequest>
{
    private const string InvalidPayload = "Invalid registration payload.";

    public RegisterValidator()
    {
        RuleFor(x => x).Custom((request, context) =>
        {
            var userName = request.UserName?.Trim() ?? string.Empty;
            var email = request.Email?.Trim() ?? string.Empty;
            var password = request.Password?.Trim() ?? string.Empty;
            var displayName = request.DisplayName?.Trim() ?? string.Empty;

            if (!IsValid(userName, email, password, displayName))
            {
                context.AddFailure(InvalidPayload);
            }
        });
    }

    private static bool IsValid(string userName, string email, string password, string displayName)
    {
        if (userName.Length is < 3 or > 128)
        {
            return false;
        }

        if (email.Length is < 1 or > 256 || !LooksLikeEmail(email))
        {
            return false;
        }

        if (password.Length is < 8 or > 200)
        {
            return false;
        }

        if (displayName.Length is < 1 or > 256)
        {
            return false;
        }

        return true;
    }

    private static bool LooksLikeEmail(string email)
    {
        if (email.Contains(' '))
        {
            return false;
        }

        var at = email.IndexOf('@');
        return at > 0 && at == email.LastIndexOf('@') && at < email.Length - 1;
    }
}
