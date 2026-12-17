namespace iM.SSO.Api.Features.Auth.ResetPassword;

public sealed record ResetPasswordRequest(string Token, string Password);
