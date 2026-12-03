using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using StockFlow.Application.Users;

namespace StockFlow.Infrastructure.Security;

/// <summary>PBKDF2 with HMAC-SHA512, a salt per password and the number of iterations inside the hash.</summary>
internal sealed class PasswordHasher : IPasswordHasher
{
    // What OWASP recommends for PBKDF2 with HMAC-SHA512. The default of the package is 100,000.
    private const int Iterations = 210_000;

    // The package only passes the user along to whoever overrides it.
    private static readonly object NoUser = new();

    private readonly PasswordHasher<object> _hasher =
        new(Options.Create(new PasswordHasherOptions { IterationCount = Iterations }));

    // Made here, and not on the first unknown user, who would then take twice as long to refuse.
    private readonly string _hashOfNobody;

    public PasswordHasher() => _hashOfNobody = Hash(Guid.NewGuid().ToString());

    public string Hash(string password) => _hasher.HashPassword(NoUser, password);

    public bool Verify(string? hash, string password)
    {
        var result = _hasher.VerifyHashedPassword(NoUser, hash ?? _hashOfNobody, password);
        return hash is not null && result is not PasswordVerificationResult.Failed;
    }
}
