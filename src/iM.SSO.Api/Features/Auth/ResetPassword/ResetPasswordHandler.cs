namespace iM.SSO.Api.Features.Auth.ResetPassword;

public sealed class ResetPasswordHandler
{
    public Task HandleAsync(ResetPasswordRequest request, CancellationToken cancellationToken) =>
        Task.CompletedTask;
}
