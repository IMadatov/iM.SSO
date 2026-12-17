namespace iM.SSO.Api.Features.Auth.ForgotPassword;

public sealed class ForgotPasswordHandler
{
    public Task HandleAsync(ForgotPasswordRequest request, CancellationToken cancellationToken) =>
        Task.CompletedTask;
}
