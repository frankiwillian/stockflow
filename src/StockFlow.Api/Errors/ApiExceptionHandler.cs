using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using StockFlow.Application.Common;
using StockFlow.Domain.Common;

namespace StockFlow.Api.Errors;

/// <summary>
/// Turns known exceptions into ProblemDetails (RFC 9457) with a stable <c>code</c> extension:
/// 400 validation (ValidationProblemDetails with the errors by field), 401 refused login, 404 not found, 409 conflict,
/// 422 business rule, 400 malformed request. Anything else stays a 500.
/// </summary>
internal sealed class ApiExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is RequestValidationException validation)
        {
            httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
            return await problemDetails.TryWriteAsync(new ProblemDetailsContext
            {
                HttpContext = httpContext,
                Exception = exception,
                ProblemDetails = new HttpValidationProblemDetails(validation.Errors)
                {
                    Status = StatusCodes.Status400BadRequest,
                    Extensions = { ["code"] = validation.Code },
                },
            });
        }

        var (status, title, code) = exception switch
        {
            AuthenticationFailedException e => (StatusCodes.Status401Unauthorized, "Authentication failed", e.Code),
            NotFoundException e => (StatusCodes.Status404NotFound, "Resource not found", e.Code),
            ConflictException e => (StatusCodes.Status409Conflict, "Conflict", e.Code),
            DomainException e => (StatusCodes.Status422UnprocessableEntity, "Business rule violated", e.Code),
            BadHttpRequestException e => (e.StatusCode, "Invalid request", "request.invalid"),
            _ => (0, string.Empty, string.Empty),
        };

        if (status == 0)
        {
            return false;
        }

        httpContext.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = status,
                Title = title,
                // Framework messages for malformed requests expose parameter and type names; keep them out.
                Detail = exception is BadHttpRequestException
                    ? "The request body or parameters could not be read."
                    : exception.Message,
                Extensions = { ["code"] = code },
            },
        });
    }
}
