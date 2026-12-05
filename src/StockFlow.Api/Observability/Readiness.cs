using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace StockFlow.Api.Observability;

/// <summary>
/// Whether the Api can do its work: the checks of every dependency. The answer is kept for a few seconds, so probes
/// from several places, or one that repeats too fast, do not open a connection to each dependency every time.
/// </summary>
internal sealed class Readiness(HealthCheckService checks, TimeProvider clock)
{
    public static readonly TimeSpan KeptFor = TimeSpan.FromSeconds(5);

    private readonly Lock _lock = new();
    private Task<HealthReport>? _running;
    private DateTimeOffset _checkedAt;

    public Task<HealthReport> CheckAsync(CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            // A check that is still running is shared, and a finished one is kept for a while.
            if (_running is null || (_running.IsCompleted && clock.GetUtcNow() - _checkedAt >= KeptFor))
            {
                _running = RunAsync();
            }

            return _running.WaitAsync(cancellationToken);
        }
    }

    private async Task<HealthReport> RunAsync()
    {
        // Every check has its own timeout (DependencyInjection.HealthCheckTimeout), so nothing waits forever.
        var report = await checks.CheckHealthAsync(predicate: null, CancellationToken.None);
        lock (_lock)
        {
            _checkedAt = clock.GetUtcNow();
        }

        return report;
    }
}
