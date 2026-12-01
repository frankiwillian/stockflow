namespace StockFlow.Domain.Common;

/// <summary>
/// A business rule was broken. <see cref="Code"/> is stable and safe to expose to clients
/// (for example in ProblemDetails); the message is meant for people.
/// </summary>
public sealed class DomainException : Exception
{
    public DomainException(string code, string message)
        : base(message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        Code = code;
    }

    public string Code { get; }
}
