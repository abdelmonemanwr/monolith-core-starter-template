using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Monolith.Application.Abstractions.Security;

namespace Monolith.Infrastructure.Security;

/// <summary>256 bits from the OS CSPRNG, URL-safe. A fast SHA-256 is enough for the stored hash because the input is random, not guessable.</summary>
internal sealed class SecureTokenGenerator : ISecureTokenGenerator
{
    private const int TokenBytes = 32;

    public SecureToken Generate()
    {
        var value = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenBytes));
        return new SecureToken(value, Hash(value));
    }

    public string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
