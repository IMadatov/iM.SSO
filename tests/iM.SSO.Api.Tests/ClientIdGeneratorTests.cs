using iM.SSO.Api.Common.Security;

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
        Assert.True(a.Length <= 128);
    }
}