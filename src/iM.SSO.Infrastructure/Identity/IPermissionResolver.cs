namespace iM.SSO.Infrastructure.Identity;

public interface IPermissionResolver
{
    Task<IReadOnlyList<string>> GetRoleNamesAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> GetEffectivePermissionsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
