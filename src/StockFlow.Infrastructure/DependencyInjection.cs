using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Caching;
using StockFlow.Application.Products;
using StockFlow.Application.Purchasing;
using StockFlow.Application.Replenishment;
using StockFlow.Application.Reports;
using StockFlow.Application.Sales;
using StockFlow.Application.Stock;
using StockFlow.Application.Users;
using StockFlow.Domain.Common;
using StockFlow.Domain.Replenishment;
using StockFlow.Infrastructure.Caching;
using StockFlow.Infrastructure.HealthChecks;
using StockFlow.Infrastructure.Jobs;
using StockFlow.Infrastructure.Messaging;
using StockFlow.Infrastructure.Persistence;
using StockFlow.Infrastructure.Persistence.Reports;
using StockFlow.Infrastructure.Persistence.Repositories;
using StockFlow.Infrastructure.Security;

namespace StockFlow.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "SqlServer";

    private const string OrderCostKey = "Replenishment:OrderCost";
    private const string AnnualHoldingRateKey = "Replenishment:AnnualHoldingRate";

    /// <summary>Connects to the cache in the background. The system works without it.</summary>
    public static void OpenCacheConnection(this IServiceProvider services) => services.GetRequiredService<RedisConnection>().Open();

    /// <summary>
    /// Registers persistence and the replenishment parameters. Configuration is read when a service is
    /// first created, so hosts and tests can change it after registration.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddDbContext<StockFlowDbContext>((provider, options) =>
            options.UseSqlServer(
                GetConnectionString(provider.GetRequiredService<IConfiguration>()),
                sql => sql.EnableRetryOnFailure()));

        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IStockRepository, StockRepository>();
        services.AddScoped<ISalesOrderRepository, SalesOrderRepository>();
        services.AddScoped<IPurchaseSuggestionRepository, PurchaseSuggestionRepository>();
        services.AddScoped<IProductIndicatorsRepository, ProductIndicatorsRepository>();
        services.AddScoped<ICompanyRepository, CompanyRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IUserSessionRepository, UserSessionRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IAbcReportReader, AbcReportReader>();
        services.AddScoped<IReplenishmentReader, ReplenishmentReader>();
        services.AddMessaging();
        services.AddSingleton<RedisConnection>();
        services.AddSingleton<RedisPause>();
        services.AddSingleton<PendingInvalidations>();
        services.AddScoped<IQueryCache, RedisQueryCache>();
        services.AddJobStorage();

        // The Worker registers them too, because it has the same handlers, but never needs the key.
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<IAccessTokenIssuer, AccessTokenIssuer>();
        services.AddSingleton(provider => JwtSigningKey.Create(
            provider.GetRequiredService<IConfiguration>(),
            provider.GetRequiredService<IHostEnvironment>().IsDevelopment()));

        services.AddSingleton(provider => GetReplenishmentParameters(provider.GetRequiredService<IConfiguration>()));

        services.AddHealthChecks()
            .AddDbContextCheck<StockFlowDbContext>("sqlserver", customTestQuery: SqlServerHealthCheck.CanConnectAsync)
            .AddCheck<RabbitMqHealthCheck>("rabbitmq")
            .AddCheck<RedisHealthCheck>("redis", HealthStatus.Degraded);

        // Every check (including the EF one, whose registration takes no timeout) gets the same limit.
        // The checks also cap their own connection timeouts below it, because a timeout only cancels the token.
        services.Configure<HealthCheckServiceOptions>(options =>
        {
            foreach (var registration in options.Registrations)
            {
                registration.Timeout = HealthCheckTimeout;
            }
        });

        return services;
    }

    public static readonly TimeSpan HealthCheckTimeout = TimeSpan.FromSeconds(3);

    /// <exception cref="InvalidOperationException">The connection string is not set.</exception>
    public static string GetConnectionString(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Connection string 'ConnectionStrings:{ConnectionStringName}' is not set. " +
                "See the 'Connection strings' section of the README to set it with dotnet user-secrets.");
        }

        return connectionString;
    }

    /// <summary>Costs behind the economic order quantity. Every value is optional and has a default.</summary>
    /// <exception cref="InvalidOperationException">A value is set but is not valid.</exception>
    private static ReplenishmentParameters GetReplenishmentParameters(IConfiguration configuration)
    {
        var orderCost = GetDecimal(configuration, OrderCostKey, ReplenishmentParameters.DefaultOrderCost);
        var annualHoldingRate = GetDecimal(
            configuration, AnnualHoldingRateKey, ReplenishmentParameters.DefaultAnnualHoldingRate);

        try
        {
            return ReplenishmentParameters.Create(orderCost, annualHoldingRate);
        }
        catch (DomainException exception)
        {
            var key = exception.Code == "replenishment.invalid_order_cost" ? OrderCostKey : AnnualHoldingRateKey;
            throw new InvalidOperationException($"Configuration '{key}' is not valid. {exception.Message}", exception);
        }
    }

    private static decimal GetDecimal(IConfiguration configuration, string key, decimal defaultValue)
    {
        var value = configuration[key];
        if (string.IsNullOrWhiteSpace(value))
        {
            return defaultValue;
        }

        // Float accepts no thousands separator, so a decimal comma is an error instead of reading 0,25 as 25.
        return decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            ? number
            : throw new InvalidOperationException(
                $"Configuration '{key}' must be a number with a decimal point, such as 0.25. It is '{value}'.");
    }

    /// <summary>Creates the database if needed and applies pending migrations. Meant for development; production runs them as a deploy step.</summary>
    public static async Task MigrateDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<StockFlowDbContext>();
        await context.CreateDatabaseIfMissingAsync(cancellationToken);
        await context.Database.MigrateAsync(cancellationToken);
    }
}
