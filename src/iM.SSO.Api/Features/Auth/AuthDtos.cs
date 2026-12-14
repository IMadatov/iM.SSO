namespace iM.SSO.Api.Features.Auth;

public sealed record SignInRequest(string Email, string Password);

public sealed record RefreshRequest(string RefreshToken);

public sealed record SignInWithTokenRequest(string AccessToken);

public sealed record ForgotPasswordRequest(string Email);

public sealed record ResetPasswordRequest(string Token, string Password);

public sealed record TokenResponse(string AccessToken, string RefreshToken, int ExpiresIn);

public sealed record MeResponse(string Id, string Email, string Name, IReadOnlyList<string> Permissions);

public sealed record SignOutResponse(bool Success);
