using Hangfire;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace StockFlow.Infrastructure.Jobs;

/// <summary>Runs the jobs in this process, after storing when each one is due.</summary>
internal sealed partial class JobServerService(
    JobStorage storage,
    JobActivator activator,
    IRecurringJobManager recurringJobs,
    ILogger<JobServerService> logger) : BackgroundService
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // The database may be down, or not have its tables yet: in Development the Api creates them.
        while (!TrySchedule())
        {
            await Task.Delay(RetryDelay, stoppingToken);
        }

        var options = new BackgroundJobServerOptions
        {
            Activator = activator,
            // Each job reads a whole company, so a few at a time are enough.
            WorkerCount = 2,
        };
        using var server = new BackgroundJobServer(options, storage);
        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        finally
        {
            // The jobs in progress are cancelled, and run again when a server is back.
            server.SendStop();
            await server.WaitForShutdownAsync(CancellationToken.None);
        }
    }

    private bool TrySchedule()
    {
        try
        {
            // A night without a server is made up for, once, when there is one again.
            recurringJobs.AddOrUpdate<RecalculationJobs>(
                JobNames.NightlyRecalculation,
                job => job.RecalculateAllAsync(CancellationToken.None),
                JobNames.NightlyRecalculationCron,
                new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });
            return true;
        }
#pragma warning disable CA1031 // Whatever it is, the Worker keeps its other work and tries again.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogNotScheduled(logger, exception.Message, RetryDelay.TotalSeconds);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not schedule the jobs: {Reason} Trying again in {Seconds} s")]
    private static partial void LogNotScheduled(ILogger logger, string reason, double seconds);
}
