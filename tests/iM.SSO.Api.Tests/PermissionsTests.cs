using iM.SSO.Api.Common.Identity;

namespace iM.SSO.Api.Tests;

public sealed class PermissionsTests
{
    [Fact]
    public void NormalizeEffective_collapses_wildcard()
    {
        var permissions = Permissions.NormalizeEffective(
            [Permissions.AdminRead, Permissions.All, Permissions.RoleRead]);

        Assert.Equal([Permissions.All], permissions);
    }

    [Fact]
    public void NormalizeEffective_unions_and_sorts_without_wildcard()
    {
        var permissions = Permissions.NormalizeEffective(
            [Permissions.EventsRead, Permissions.AdminRead, Permissions.AdminRead, Permissions.ClientsManage]);

        Assert.Equal(
            [Permissions.AdminRead, Permissions.ClientsManage, Permissions.EventsRead],
            permissions);
    }

    [Fact]
    public void SeedByRole_admin_has_wildcard()
    {
        Assert.Equal([Permissions.All], Permissions.SeedByRole[SystemRoles.Admin]);
    }

    [Fact]
    public void SeedByRole_moderator_has_scoped_permissions_without_wildcard()
    {
        var permissions = Permissions.SeedByRole[SystemRoles.Moderator];

        Assert.Contains(Permissions.AdminRead, permissions);
        Assert.Contains(Permissions.RoleRead, permissions);
        Assert.DoesNotContain(Permissions.All, permissions);
    }

    [Fact]
    public void IsKnown_accepts_catalog_and_wildcard()
    {
        Assert.True(Permissions.IsKnown(Permissions.All));
        Assert.True(Permissions.IsKnown(Permissions.RoleWrite));
        Assert.False(Permissions.IsKnown("not.a.permission"));
    }

    [Fact]
    public void CatalogGroups_groups_by_resource()
    {
        var groups = Permissions.CatalogGroups();
        var admin = Assert.Single(groups, g => g.Resource == "admin");
        Assert.Contains("read", admin.Actions);
        Assert.Contains("write", admin.Actions);
    }
}
