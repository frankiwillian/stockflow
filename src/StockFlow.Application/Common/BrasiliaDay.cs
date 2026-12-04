namespace StockFlow.Application.Common;

/// <summary>
/// The day on the calendar of who uses the system, for the periods shown to people. The time zone is fixed at UTC−3,
/// because Brazil has had no daylight saving time since 2019.
/// </summary>
public static class BrasiliaDay
{
    private static readonly TimeSpan Offset = TimeSpan.FromHours(-3);

    public static DateOnly Today(TimeProvider clock) => DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(Offset).DateTime);

    /// <summary>Midnight in Brasília, when the day starts.</summary>
    public static DateTimeOffset StartOf(DateOnly day) => new(day, TimeOnly.MinValue, Offset);
}
