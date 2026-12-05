using Microsoft.Extensions.Diagnostics.HealthChecks;
using Moq;
using StockFlow.Api.Observability;

namespace StockFlow.UnitTests.Api;

public class ReadinessTests
{
    private readonly Mock<HealthCheckService> _checks = new();
    private readonly MovingClock _clock = new();
    private int _runs;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class MovingClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private Readiness Create(Func<Task>? whileChecking = null)
    {
        _checks
            .Setup(c => c.CheckHealthAsync(It.IsAny<Func<HealthCheckRegistration, bool>?>(), It.IsAny<CancellationToken>()))
            .Returns(async () =>
            {
                Interlocked.Increment(ref _runs);
                if (whileChecking is not null)
                {
                    await whileChecking();
                }

                return new HealthReport(new Dictionary<string, HealthReportEntry>(), TimeSpan.Zero);
            });
        return new Readiness(_checks.Object, _clock);
    }

    [Fact]
    public async Task Check_AgainWithinFiveSeconds_ShouldNotRunTheChecks()
    {
        var readiness = Create();

        var first = await readiness.CheckAsync(Ct);
        _clock.Now = _clock.Now.AddSeconds(4.9);
        var second = await readiness.CheckAsync(Ct);

        second.ShouldBeSameAs(first);
        _runs.ShouldBe(1);
    }

    [Fact]
    public async Task Check_AfterFiveSeconds_ShouldRunTheChecksAgain()
    {
        var readiness = Create();

        await readiness.CheckAsync(Ct);
        _clock.Now = _clock.Now.AddSeconds(5);
        await readiness.CheckAsync(Ct);

        _runs.ShouldBe(2);
    }

    // A probe that arrives while the database is slow does not open another connection.
    [Fact]
    public async Task Check_ManyAtTheSameTime_ShouldRunTheChecksOnce()
    {
        var release = new TaskCompletionSource();
        var readiness = Create(() => release.Task);

        var probes = Enumerable.Range(0, 5).Select(_ => readiness.CheckAsync(Ct)).ToList();
        release.SetResult();
        await Task.WhenAll(probes);

        _runs.ShouldBe(1);
    }

    // The checks of one probe answer every other: a probe that gives up must not cancel them.
    [Fact]
    public async Task Check_CancelledByItsCaller_ShouldNotCancelTheChecks()
    {
        var release = new TaskCompletionSource();
        var readiness = Create(() => release.Task);
        using var gaveUp = new CancellationTokenSource();

        var cancelled = readiness.CheckAsync(gaveUp.Token);
        var other = readiness.CheckAsync(Ct);
        await gaveUp.CancelAsync();
        release.SetResult();

        await Should.ThrowAsync<OperationCanceledException>(() => cancelled);
        (await other).Status.ShouldBe(HealthStatus.Healthy);
        _checks.Verify(c => c.CheckHealthAsync(It.IsAny<Func<HealthCheckRegistration, bool>?>(), CancellationToken.None), Times.Once);
    }
}
