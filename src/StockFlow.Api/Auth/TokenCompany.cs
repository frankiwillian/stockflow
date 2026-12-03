using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using StockFlow.Application.Common;
using StockFlow.Infrastructure.Security;

namespace StockFlow.Api.Auth;

/// <summary>The company in the access token becomes the one of the request. Nothing else in the request chooses it.</summary>
internal static class TokenCompany
{
    public static Task SetTenantAsync(TokenValidatedContext context)
    {
        if (Guid.TryParse(context.Principal?.FindFirstValue(AccessTokenClaims.CompanyId), out var companyId) && companyId != Guid.Empty)
        {
            context.HttpContext.RequestServices.GetRequiredService<TenantContext>().Set(companyId);
        }
        else
        {
            // Issued before the users had companies. A refresh gives one with it.
            context.Fail("The access token has no company.");
        }

        return Task.CompletedTask;
    }
}
