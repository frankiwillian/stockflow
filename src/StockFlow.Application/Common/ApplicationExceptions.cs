namespace StockFlow.Application.Common;

/// <summary>The requested resource does not exist (HTTP 404).</summary>
public sealed class NotFoundException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

/// <summary>The request conflicts with the current state, such as a duplicate key or a concurrent update (HTTP 409).</summary>
public sealed class ConflictException(string code, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public string Code { get; } = code;
}
