using System.Buffers.Text;
using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;

namespace StockFlow.Domain.Users;

/// <summary>
/// The secret that renews a session without the password: the id of the session and 32 random bytes.
/// Only its hash is stored, so reading the database is not enough to enter as someone.
/// </summary>
public sealed class RefreshToken
{
    /// <summary>Bytes of a SHA-256. A slow hash is for passwords: 256 random bits cannot be guessed.</summary>
    public const int HashLength = SHA256.HashSizeInBytes;

    private const int SessionIdLength = 16;
    private const int SecretLength = 32;

    private readonly byte[] _secret;

    private RefreshToken(Guid sessionId, byte[] secret)
    {
        SessionId = sessionId;
        _secret = secret;
    }

    public Guid SessionId { get; }

    /// <summary>What the client keeps.</summary>
    public string Value => Base64Url.EncodeToString([.. SessionId.ToByteArray(), .. _secret]);

    public static RefreshToken New(Guid sessionId) => new(sessionId, RandomNumberGenerator.GetBytes(SecretLength));

    public static bool TryParse(string? value, [NotNullWhen(true)] out RefreshToken? token)
    {
        token = null;
        Span<byte> bytes = stackalloc byte[SessionIdLength + SecretLength];

        // Checked before decoding: the client decides the size of the text.
        if (value is null
            || value.Length != Base64Url.GetEncodedLength(bytes.Length)
            || !Base64Url.IsValid(value)
            || !Base64Url.TryDecodeFromChars(value, bytes, out var written)
            || written != bytes.Length)
        {
            return false;
        }

        token = new RefreshToken(new Guid(bytes[..SessionIdLength]), bytes[SessionIdLength..].ToArray());
        return true;
    }

#pragma warning disable CA1024 // It computes a new array each time, so it is not a property.
    public byte[] ComputeHash() => SHA256.HashData(_secret);
#pragma warning restore CA1024

    /// <summary>Never the secret, so it cannot end up in a log by accident.</summary>
    public override string ToString() => $"Refresh token of the session {SessionId}";
}
