using StockFlow.Application.Common;

namespace StockFlow.Api.Users;

/// <summary>Placeholder until JWT authentication (S4-01) provides the real user.</summary>
internal sealed class AnonymousCurrentUser : ICurrentUser
{
    public string Name => "anonymous";
}
