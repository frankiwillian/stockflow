using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace StockFlow.Api.Auth;

/// <summary>Puts the login in the OpenAPI document: the Authorize button of Swagger, and who can call each operation.</summary>
internal static class OpenApiAuth
{
    private const string SchemeName = "Bearer";

    public static OpenApiOptions AddAuth(this OpenApiOptions options) => options
        .AddDocumentTransformer((document, _, _) =>
        {
            document.AddComponent<IOpenApiSecurityScheme>(SchemeName, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "The `accessToken` that `POST /api/auth/login` answers, without the word Bearer.",
            });
            return Task.CompletedTask;
        })
        .AddOperationTransformer((operation, context, _) =>
        {
            var metadata = context.Description.ActionDescriptor.EndpointMetadata;
            if (metadata.OfType<IAllowAnonymous>().Any())
            {
                return Task.CompletedTask;
            }

            operation.Security = [new() { [new OpenApiSecuritySchemeReference(SchemeName, context.Document)] = [] }];

            // Without a policy, the fallback asks only for a login. A test refuses it, but the document still has to open.
            var policy = metadata.OfType<IAuthorizeData>().Select(data => data.Policy).OfType<string>().FirstOrDefault(Policies.Read);
            operation.Description = $"**Roles:** {string.Join(", ", Policies.Roles[policy])}.\n\n{operation.Description}".TrimEnd();
            return Task.CompletedTask;
        });
}
