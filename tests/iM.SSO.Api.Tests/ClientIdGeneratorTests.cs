using iM.SSO.Infrastructure.Security;

namespace iM.SSO.Api.Tests;

public sealed class ClientIdGeneratorTests
{
    [Fact]
    public void Create_returns_prefixed_url_safe_id()
    {
        var a = ClientIdGenerator.Create();
        var b = ClientIdGenerator.Create();
        Assert.False(string.IsNullOrWhiteSpace(a));
        Assert.NotEqual(a, b);
        Assert.StartsWith(ClientIdGenerator.Prefix, a);
        Assert.Equal("imssocid-", ClientIdGenerator.Prefix);
        Assert.Equal(5, ClientIdGenerator.MaxCreateAttempts);
        Assert.Matches("^imssocid-[A-Za-z0-9_-]+$", a);
        Assert.True(a.Length <= ClientIdGenerator.MaxLength);
    }

    [Fact]
    public void Create_includes_name_slug_after_prefix()
    {
        var id = ClientIdGenerator.Create("HR Portal");
        Assert.StartsWith("imssocid-hr-portal-", id);
        Assert.Matches("^imssocid-hr-portal-[A-Za-z0-9_-]+$", id);
        Assert.True(id.Length <= ClientIdGenerator.MaxLength);
    }

    [Fact]
    public void Create_falls_back_to_prefix_when_name_has_no_slug()
    {
        var id = ClientIdGenerator.Create("!!!");
        Assert.Matches("^imssocid-[A-Za-z0-9_-]+$", id);
        Assert.DoesNotContain("--", id);
    }

    [Fact]
    public void Create_truncates_long_name_slug_to_max_length()
    {
        var id = ClientIdGenerator.Create(new string('a', 200));
        Assert.StartsWith(ClientIdGenerator.Prefix, id);
        Assert.True(id.Length <= ClientIdGenerator.MaxLength);
        Assert.Matches("^imssocid-a+-[A-Za-z0-9_-]+$", id);
    }
}
