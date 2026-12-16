using System.Security.Cryptography;

namespace iM.SSO.Api.Common.Security;

public static class ClientIdGenerator
{
    public const string Prefix = "imssocid-";
    public const int MaxCreateAttempts = 5;

    public static string Create()
    {
        Span<byte> bytes = stackalloc byte[32];
        RandomNumberGenerator.Fill(bytes);
        var body = Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return Prefix + body;
    }
}