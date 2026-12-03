namespace StockFlow.Application.Common;

/// <summary>The requested resource does not exist (HTTP 404).</summary>
public sealed class NotFoundException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

/// <summary>The request shape is invalid (HTTP 400), with the messages grouped by property.</summary>
public sealed class RequestValidationException(IReadOnlyDictionary<string, string[]> errors)
    : Exception("One or more validation errors occurred.")
{
    public string Code { get; } = "request.validation";

    public IReadOnlyDictionary<string, string[]> Errors { get; } = errors;
}

/// <summary>The request conflicts with the current state, such as a duplicate key or a concurrent update (HTTP 409).</summary>
public sealed class ConflictException(string code, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public string Code { get; } = code;
}

/// <summary>The password or the refresh token was refused (HTTP 401). The message never says which part is wrong.</summary>
public sealed class AuthenticationFailedException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}
