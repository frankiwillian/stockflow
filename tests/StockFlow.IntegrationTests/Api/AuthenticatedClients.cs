using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.Application.Users;
using StockFlow.Domain.Users;

namespace StockFlow.IntegrationTests.Api;

public static class AuthenticatedClients
{
    /// <summary>Signs what the tests record: the test user of Development with that role.</summary>
    public static string UserNameOf(UserRole role) => role switch
    {
        UserRole.Operator => "operador",
        UserRole.Buyer => "comprador",
        _ => "gestor",
    };

    /// <summary>
    /// A client with a token that the Api itself issued, without the cost of a password hash per test.
    /// The login has its own tests (<see cref="AuthEndpointsTests"/>).
    /// </summary>
    public static HttpClient CreateClientAs(this WebApplicationFactory<Program> factory, UserRole role)
    {
        ArgumentNullException.ThrowIfNull(factory);
        var client = factory.CreateClient();
        var user = User.Create(UserNameOf(role), role, "unused", DateTimeOffset.UtcNow);
        var token = factory.Services.GetRequiredService<IAccessTokenIssuer>().Issue(user, Guid.NewGuid());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Value);
        return client;
    }
}
