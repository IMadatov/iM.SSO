using System.Security.Cryptography;

namespace iM.SSO.Infrastructure.Security;

public static class ClientSecretGenerator
{
    public const string Prefix = "imssocs-";

    public static string Create()
    {
        Span<byte> bytes = stackalloc byte[32];
        RandomNumberGenerator.Fill(bytes);
        var body = Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return Prefix + body;
    }
}