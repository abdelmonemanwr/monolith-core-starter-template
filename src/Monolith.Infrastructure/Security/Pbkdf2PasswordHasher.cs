using System.Globalization;
using System.Security.Cryptography;
using Monolith.Application.Abstractions.Security;

namespace Monolith.Infrastructure.Security;

/// <summary>
/// PBKDF2-HMAC-SHA256 from the BCL (no extra package). Stored as <c>v1.{iterations}.{salt}.{hash}</c>: the version and
/// iteration count travel with the hash, so the work factor can be raised later without invalidating old hashes.
/// 600k iterations is the OWASP guidance for this algorithm.
/// </summary>
internal sealed class Pbkdf2PasswordHasher : IPasswordHasher
{
    private const string Version = "v1";
    private const char Separator = '.';
    private const int Iterations = 600_000;
    private const int SaltBytes = 16;
    private const int HashBytes = 32;

    // Verify trusts the iteration count in the stored string; cap it so a tampered row cannot become a CPU bomb.
    private const int MaxIterations = 5_000_000;

    public string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltBytes);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashBytes);

        return string.Join(Separator, Version, Iterations.ToString(CultureInfo.InvariantCulture),
            Convert.ToBase64String(salt), Convert.ToBase64String(hash));
    }

    public bool Verify(string password, string passwordHash)
    {
        var parts = passwordHash.Split(Separator);
        if (parts.Length != 4
            || parts[0] != Version
            || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var iterations)
            || iterations is < 1 or > MaxIterations)
            return false;

        try
        {
            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);

            // Constant-time comparison: a plain equality leaks how many leading bytes matched.
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
