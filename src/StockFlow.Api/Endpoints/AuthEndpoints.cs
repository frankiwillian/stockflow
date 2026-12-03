using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using StockFlow.Api.Auth;
using StockFlow.Application.Common.Messaging;
using StockFlow.Application.Users;
using StockFlow.Infrastructure.Security;

namespace StockFlow.Api.Endpoints;

// Validation runs in the Application pipeline (ValidationBehavior); ProducesValidationProblem documents its 400.
internal static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Auth");

        group.MapPost("/login", LoginAsync)
            .WithName("Login")
            .WithSummary("Starts a session with the user name and the password.")
            .WithDescription(
                "Copy the `accessToken` of the answer to the **Authorize** button. It lasts 15 minutes. " +
                "In Development there are test users, all with the password of the example: `operador`, `comprador` and `gestor` in one company, and `gestor2` in another. " +
                "Each person only sees the data of their own company. " +
                "An unknown user and a wrong password answer the same 401 `auth.invalid_credentials`. " +
                "After 10 attempts in a minute from the same address, the answer is 429 `auth.too_many_attempts`.")
            .AllowAnonymous()
            .RequireRateLimiting(AuthExtensions.LoginRateLimit)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        group.MapPost("/refresh", RefreshAsync)
            .WithName("RefreshSession")
            .WithSummary("Trades a refresh token for new tokens, without the password.")
            .WithDescription(
                "Each refresh token works once and lasts 7 days. Using one that was already traded ends the session, because " +
                "two people may hold it: every token of the session then answers 401 `auth.invalid_refresh_token`. " +
                "So make one call at a time: of two with the same token, the second gets 409 or, if it arrives a little later, ends the session.")
            .AllowAnonymous()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/logout", LogoutAsync)
            .WithName("Logout")
            .WithSummary("Ends the session of the access token.")
            .WithDescription("The refresh token stops working at once. The access token still works until it expires, in up to 15 minutes.")
            .RequirePolicy(Policies.Read);

        return app;
    }

    private static async Task<Ok<TokenResponse>> LoginAsync(
        LoginRequest request,
        HttpResponse response,
        ISender sender,
        CancellationToken cancellationToken) =>
        Tokens(response, await sender.SendAsync(request.ToCommand(), cancellationToken));

    private static async Task<Ok<TokenResponse>> RefreshAsync(
        RefreshSessionRequest request,
        HttpResponse response,
        ISender sender,
        CancellationToken cancellationToken) =>
        Tokens(response, await sender.SendAsync(request.ToCommand(), cancellationToken));

    private static async Task<NoContent> LogoutAsync(ClaimsPrincipal user, ISender sender, CancellationToken cancellationToken)
    {
        // Always there: only this Api issues the tokens.
        var sessionId = Guid.Parse(user.FindFirstValue(AccessTokenClaims.SessionId)!);
        await sender.SendAsync(new LogoutCommand(sessionId), cancellationToken);
        return TypedResults.NoContent();
    }

    private static Ok<TokenResponse> Tokens(HttpResponse response, TokenResponse tokens)
    {
        response.Headers.CacheControl = "no-store";
        return TypedResults.Ok(tokens);
    }
}
