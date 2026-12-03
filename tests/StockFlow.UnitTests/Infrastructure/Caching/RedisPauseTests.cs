using Shouldly;
using StockFlow.Infrastructure.Caching;

namespace StockFlow.UnitTests.Infrastructure.Caching;

public class RedisPauseTests
{
    private sealed class MovingClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private readonly MovingClock _clock = new();
    private readonly RedisPause _pause;

    public RedisPauseTests() => _pause = new RedisPause(_clock);

    [Fact]
    public void BeforeAnyFailure_ShouldNotBeActive() => _pause.IsActive.ShouldBeFalse();

    [Fact]
    public void Start_ShouldLastForTheDurationAndThenEnd()
    {
        _pause.Start().ShouldBeTrue();

        _clock.Now += RedisPause.Duration - TimeSpan.FromMilliseconds(1);
        _pause.IsActive.ShouldBeTrue();

        _clock.Now += TimeSpan.FromMilliseconds(1);
        _pause.IsActive.ShouldBeFalse();
    }

    [Fact]
    public void Start_ShouldTellOnlyTheFirstFailureOfAPause()
    {
        _pause.Start().ShouldBeTrue();
        _pause.Start().ShouldBeFalse();

        _clock.Now += RedisPause.Duration;
        _pause.Start().ShouldBeTrue();
    }
}
