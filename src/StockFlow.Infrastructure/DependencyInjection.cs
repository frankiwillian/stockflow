using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.Application.Common;
using StockFlow.Application.Products;
using StockFlow.Application.Sales;
using StockFlow.Application.Stock;
using StockFlow.Infrastructure.HealthChecks;
using StockFlow.Infrastructure.Persistence;
using StockFlow.Infrastructure.Persistence.Repositories;

namespace StockFlow.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "SqlServer";

    /// <summary>
    /// Registers persistence. The connection string is read from configuration when the DbContext
    /// is created, so hosts and tests can change configuration after registration.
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
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        services.AddHealthChecks()
            .AddDbContextCheck<StockFlowDbContext>("sqlserver", customTestQuery: SqlServerHealthCheck.CanConnectAsync)
            .AddCheck<RabbitMqHealthCheck>("rabbitmq")
            .AddCheck<RedisHealthCheck>("redis");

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

    /// <summary>Applies pending migrations. Meant for development; production runs them as a deploy step.</summary>
    public static async Task MigrateDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<StockFlowDbContext>();
        await context.Database.MigrateAsync(cancellationToken);
    }
}
