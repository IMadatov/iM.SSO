using iM.SSO.Infrastructure.Security;

namespace iM.SSO.Api.Tests;

public sealed class ClientSecretGeneratorTests
{
    [Fact]
    public void Create_returns_url_safe_secret_with_high_entropy()
    {
        var a = ClientSecretGenerator.Create();
        var b = ClientSecretGenerator.Create();
        Assert.False(string.IsNullOrWhiteSpace(a));
        Assert.NotEqual(a, b);
        Assert.StartsWith(ClientSecretGenerator.Prefix, a);
        Assert.True(a.Length >= 32);
        Assert.Matches("^imssocs-[A-Za-z0-9_-]+$", a);
    }
}