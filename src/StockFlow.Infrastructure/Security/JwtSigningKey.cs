using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace StockFlow.Infrastructure.Security;

/// <summary>
/// The secret that signs the access tokens: whoever has it can enter as anyone. It comes from user-secrets
/// or an environment variable. In Development it is optional, so the project runs right after cloning.
/// </summary>
public sealed class JwtSigningKey
{
    public const string ConfigurationKey = "Jwt:Key";

    private const int MinBytes = 32; // The size of the HMAC-SHA256 output.

    private JwtSigningKey(byte[] key, bool isGenerated)
    {
        SecurityKey = new SymmetricSecurityKey(key);
        IsGenerated = isGenerated;
    }

    public SymmetricSecurityKey SecurityKey { get; }

    /// <summary>Made up for this run: the access tokens stop working when the Api restarts.</summary>
    public bool IsGenerated { get; }

    /// <exception cref="InvalidOperationException">The key is too short, or missing outside Development.</exception>
    public static JwtSigningKey Create(IConfiguration configuration, bool isDevelopment)
    {
        var value = configuration[ConfigurationKey];
        if (string.IsNullOrWhiteSpace(value))
        {
            return isDevelopment
                ? new JwtSigningKey(RandomNumberGenerator.GetBytes(MinBytes), isGenerated: true)
                : throw new InvalidOperationException(
                    $"Configuration '{ConfigurationKey}' is not set. See the 'Login e perfis' section of the README.");
        }

        var key = Encoding.UTF8.GetBytes(value);
        return key.Length >= MinBytes
            ? new JwtSigningKey(key, isGenerated: false)
            : throw new InvalidOperationException($"Configuration '{ConfigurationKey}' must have at least {MinBytes} bytes.");
    }
}
