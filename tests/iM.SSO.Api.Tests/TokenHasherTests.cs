using iM.SSO.Infrastructure.Security;

namespace iM.SSO.Api.Tests;

public sealed class TokenHasherTests
{
    [Fact]
    public void Authorization_code_is_43_char_base64url_and_unique()
    {
        var codes = Enumerable.Range(0, 50).Select(_ => TokenHasher.GenerateAuthorizationCode()).ToList();

        Assert.All(codes, code =>
        {
            Assert.Equal(43, code.Length);
            Assert.Matches("^[A-Za-z0-9_-]+$", code);
            Assert.Equal(64, TokenHasher.Hash(code).Length);
        });
        Assert.Equal(codes.Count, codes.Distinct(StringComparer.Ordinal).Count());
    }
}
