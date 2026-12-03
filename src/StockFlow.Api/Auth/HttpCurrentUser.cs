using StockFlow.Application.Common;

namespace StockFlow.Api.Auth;

/// <summary>The person in the access token of the request, who signs what it records.</summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    // Failing is better than an audit trail with nobody in it: every endpoint that records something requires a login.
    public string Name => accessor.HttpContext?.User.Identity?.Name
        ?? throw new InvalidOperationException("There is no authenticated user in this request.");
}
