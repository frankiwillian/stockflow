using Microsoft.Extensions.Logging;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Behaviors;
using StockFlow.Application.Common.Messaging;

namespace StockFlow.UnitTests.Application.Messaging;

public class LoggingBehaviorTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Handle_ShouldLogRequestNameAndElapsedTime()
    {
        var logger = new ListLogger<LoggingBehavior<Sample, string>>();
        var behavior = new LoggingBehavior<Sample, string>(logger);

        var response = await behavior.HandleAsync(new Sample("abc"), () => Task.FromResult("ok"), Ct);

        response.ShouldBe("ok");
        var entry = logger.Entries.ShouldHaveSingleItem();
        entry.Level.ShouldBe(LogLevel.Information);
        entry.Message.ShouldContain(nameof(Sample));
        entry.Message.ShouldContain("ms");
    }

    [Fact]
    public async Task Handle_WhenHandlerThrows_ShouldLogWarningAndRethrow()
    {
        var logger = new ListLogger<LoggingBehavior<Sample, string>>();
        var behavior = new LoggingBehavior<Sample, string>(logger);

        await Should.ThrowAsync<InvalidOperationException>(() =>
            behavior.HandleAsync(new Sample("abc"), () => throw new InvalidOperationException("boom"), Ct));

        var entry = logger.Entries.ShouldHaveSingleItem();
        entry.Level.ShouldBe(LogLevel.Warning);
        entry.Message.ShouldContain(nameof(Sample));
        entry.Message.ShouldContain(nameof(InvalidOperationException));
    }

    [Fact]
    public async Task Handle_WhenRequestIsRejected_ShouldLogInformationAndRethrow()
    {
        var logger = new ListLogger<LoggingBehavior<Sample, string>>();
        var behavior = new LoggingBehavior<Sample, string>(logger);

        await Should.ThrowAsync<NotFoundException>(() =>
            behavior.HandleAsync(new Sample("abc"), () => throw new NotFoundException("product.not_found", "Not found."), Ct));

        var entry = logger.Entries.ShouldHaveSingleItem();
        entry.Level.ShouldBe(LogLevel.Information);
        entry.Message.ShouldContain(nameof(NotFoundException));
    }

    [Fact]
    public async Task Handle_ShouldNotLogTheRequestContent()
    {
        var logger = new ListLogger<LoggingBehavior<Sample, string>>();
        var behavior = new LoggingBehavior<Sample, string>(logger);

        await behavior.HandleAsync(new Sample("secret-value"), () => Task.FromResult("ok"), Ct);

        logger.Entries.ShouldAllBe(entry => !entry.Message.Contains("secret-value"));
    }

    public sealed record Sample(string Secret) : IRequest<string>;

    private sealed class ListLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception)));
    }
}
