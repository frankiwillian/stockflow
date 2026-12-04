using System.Globalization;
using StockFlow.Application.Common;

namespace StockFlow.UnitTests.Application.Common;

public class BrasiliaDayTests
{
    [Theory]
    [InlineData("2026-12-03T20:59:59-03:00", "2026-12-03")]
    [InlineData("2026-12-03T21:00:00-03:00", "2026-12-03")] // already December 4 in UTC
    [InlineData("2026-12-03T23:59:59.9999999-03:00", "2026-12-03")]
    [InlineData("2026-12-04T00:00:00-03:00", "2026-12-04")]
    [InlineData("2027-01-01T02:59:59Z", "2026-12-31")]
    public void Today_ShouldTurnAtMidnightInBrasilia(string now, string expected)
    {
        var clock = new FixedTimeProvider(DateTimeOffset.Parse(now, CultureInfo.InvariantCulture));

        BrasiliaDay.Today(clock).ShouldBe(DateOnly.Parse(expected, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void StartOf_ShouldBeMidnightInBrasilia() =>
        BrasiliaDay.StartOf(new DateOnly(2026, 12, 3)).UtcDateTime.ShouldBe(new DateTime(2026, 12, 3, 3, 0, 0, DateTimeKind.Utc));
}
