using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace iM.SSO.Infrastructure.Security;

public static class TokenHasher
{
    public static string Hash(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public static string GenerateRefreshToken() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));

    public static string GenerateAuthorizationCode() =>
        Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
}
