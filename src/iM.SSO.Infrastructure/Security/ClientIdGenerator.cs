using System.Security.Cryptography;
using System.Text;

namespace iM.SSO.Infrastructure.Security;

public static class ClientIdGenerator
{
    public const string Prefix = "imssocid-";
    public const int MaxCreateAttempts = 5;
    public const int MaxLength = 128;

    // 32 random bytes → 43 URL-safe Base64 chars after trimming '='.
    private const int RandomBodyLength = 43;

    public static string Create(string? name = null)
    {
        var random = CreateRandomBody();
        var slug = Slugify(name);
        if (slug.Length == 0)
        {
            return Prefix + random;
        }

        var maxSlugLength = MaxLength - Prefix.Length - 1 - RandomBodyLength;
        if (slug.Length > maxSlugLength)
        {
            slug = slug[..maxSlugLength].TrimEnd('-');
        }

        return slug.Length == 0 ? Prefix + random : $"{Prefix}{slug}-{random}";
    }

    public static string Slugify(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(name.Length);
        var pendingHyphen = false;
        foreach (var ch in name.Trim().ToLowerInvariant())
        {
            if (ch is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                if (pendingHyphen && builder.Length > 0)
                {
                    builder.Append('-');
                }

                builder.Append(ch);
                pendingHyphen = false;
            }
            else
            {
                pendingHyphen = true;
            }
        }

        return builder.ToString();
    }

    private static string CreateRandomBody()
    {
        Span<byte> bytes = stackalloc byte[32];
        RandomNumberGenerator.Fill(bytes);
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
