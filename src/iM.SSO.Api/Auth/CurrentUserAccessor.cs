using System.Security.Claims;

namespace iM.SSO.Api.Auth;

public sealed class CurrentUserAccessor(IHttpContextAccessor httpContextAccessor)
{
    public bool TryGetUserId(out Guid userId)
    {
        userId = default;
        var principal = httpContextAccessor.HttpContext?.User;
        if (principal is null)
        {
            return false;
        }

        var sub = principal.FindFirstValue(ClaimTypes.NameIdentifier)
                  ?? principal.FindFirstValue("sub");
        return sub is not null && Guid.TryParse(sub, out userId);
    }
}