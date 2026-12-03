using Hangfire;
using Hangfire.SqlServer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace StockFlow.Infrastructure.Jobs;

public static class JobsServiceCollectionExtensions
{
    /// <summary>Schema of the Hangfire tables, created by a migration (AddJobStorage).</summary>
    internal const string SchemaName = "HangFire";

    /// <summary>Runs the jobs in this process.</summary>
    public static IServiceCollection AddJobServer(this IServiceCollection services) =>
        services.AddHostedService<JobServerService>();

    /// <summary>Where the jobs are stored, for the host that runs them and for the one that shows them.</summary>
    internal static IServiceCollection AddJobStorage(this IServiceCollection services)
    {
        // Registered here, and not with UseSqlServerStorage, which keeps it in a static that every host of the process shares.
        services.AddSingleton<JobStorage>(provider => new SqlServerStorage(
            DependencyInjection.GetConnectionString(provider.GetRequiredService<IConfiguration>()),
            new SqlServerStorageOptions
            {
                SchemaName = SchemaName,
                // The tables come with the migrations, so the application needs no permission to create them.
                PrepareSchemaIfNecessary = false,
                // What Hangfire recommends for its current schema. It would find out by itself, but asking the database when it
                // is created, and the database may not be there yet.
                TryAutoDetectSchemaDependentOptions = false,
                CommandBatchMaxTimeout = TimeSpan.FromMinutes(5),
                SlidingInvisibilityTimeout = TimeSpan.FromMinutes(5),
                UseRecommendedIsolationLevel = true,
                DisableGlobalLocks = true,
                UseIgnoreDupKeyOption = true,
                // There are a handful of jobs a night, so the queue does not need to be watched all the time.
                QueuePollInterval = TimeSpan.FromSeconds(2),
            }));

        return services.AddHangfire(configuration => configuration
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings());
    }
}
