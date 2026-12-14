using iM.SSO.Api.Common.Identity;

namespace iM.SSO.Api.Tests;

public sealed class PermissionsTests
{
    [Fact]
    public void Admin_has_wildcard_permission()
    {
        Assert.Equal([Permissions.All], Permissions.ForRole(SystemRoles.Admin));
    }

    [Fact]
    public void Moderator_has_scoped_permissions_without_wildcard()
    {
        var permissions = Permissions.ForRole(SystemRoles.Moderator);

        Assert.Equal(
            [Permissions.AdminRead, Permissions.ClientsManage, Permissions.EventsRead],
            permissions);
        Assert.DoesNotContain(Permissions.All, permissions);
    }
}
