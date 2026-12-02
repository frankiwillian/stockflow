using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StockFlow.Infrastructure.Persistence;

namespace StockFlow.Infrastructure.Messaging;

internal enum OutboxResult
{
    /// <summary>Nothing left to publish.</summary>
    Done,

    /// <summary>The batch was full, so there may be more.</summary>
    More,

    /// <summary>An event could not be published. It and the ones after it are still pending.</summary>
    Failed,
}

/// <summary>Publishes the pending events of the outbox and deletes the old ones.</summary>
internal sealed class OutboxProcessor(
    StockFlowDbContext context,
    RabbitMqEventPublisher publisher,
    OutboxOptions options,
    TimeProvider clock,
    ILogger<OutboxProcessor> logger)
{
    private const int PublishBatchSize = 20;

    // Below the number of locks that makes SQL Server lock the whole table, which would stop new events.
    private const int DeleteBatchSize = 1000;

    /// <summary>
    /// Publishes the oldest pending events, in order, and stops at the first failure. An event is marked only
    /// after the broker confirms it, so a crash in between repeats it instead of losing it.
    /// </summary>
    public Task<OutboxResult> PublishPendingAsync(CancellationToken stoppingToken) =>
        context.Database.CreateExecutionStrategy().ExecuteAsync(() => PublishBatchAsync(stoppingToken));

    /// <summary>
    /// Deletes the events published, and the records of events handled, before their retention times.
    /// Pending events are never deleted.
    /// </summary>
    public async Task DeleteOldAsync(CancellationToken cancellationToken)
    {
        var published = clock.GetUtcNow() - options.Retention;
        await DeleteInBatchesAsync(
            context.OutboxMessages.Where(m => m.PublishedAt < published).OrderBy(m => m.PublishedAt), cancellationToken);

        var processed = clock.GetUtcNow() - options.ProcessedRetention;
        await DeleteInBatchesAsync(
            context.ProcessedMessages.Where(m => m.ProcessedAt < processed).OrderBy(m => m.ProcessedAt), cancellationToken);
    }

    private static async Task DeleteInBatchesAsync<T>(IQueryable<T> old, CancellationToken cancellationToken)
    {
        int deleted;
        do
        {
            deleted = await old.Take(DeleteBatchSize).ExecuteDeleteAsync(cancellationToken);
        }
        while (deleted == DeleteBatchSize);
    }

    // A publishing failure is a result, not an exception: the execution strategy would retry a TimeoutException,
    // and the events already confirmed must be marked anyway.
    private async Task<OutboxResult> PublishBatchAsync(CancellationToken stoppingToken)
    {
        context.ChangeTracker.Clear();
        await using var transaction = await context.Database.BeginTransactionAsync(stoppingToken);

        // The rows stay locked until the commit, and another Worker skips them (READPAST). READCOMMITTEDLOCK is
        // what the SQL Server docs ask for with READPAST when READ_COMMITTED_SNAPSHOT is on, as in Azure SQL.
        var messages = await context.OutboxMessages
            .FromSql($"""
                SELECT TOP ({PublishBatchSize}) *
                FROM OutboxMessages WITH (UPDLOCK, READPAST, ROWLOCK, READCOMMITTEDLOCK)
                WHERE PublishedAt IS NULL
                ORDER BY Id
                """)
            .ToListAsync(stoppingToken);

        var result = messages.Count == PublishBatchSize ? OutboxResult.More : OutboxResult.Done;
        foreach (var message in messages)
        {
            if (stoppingToken.IsCancellationRequested)
            {
                break;
            }

            try
            {
                // A stop does not interrupt it: the broker could have the event without the mark.
                // The sender has its own time limit.
                await publisher.PublishAsync(message, CancellationToken.None);
                message.MarkAsPublished(clock.GetUtcNow());
            }
            catch (Exception exception)
            {
                OutboxLog.PublishFailed(logger, message.EventType, message.EventId, exception);
                result = OutboxResult.Failed;
                break;
            }
        }

        await context.SaveChangesAsync(CancellationToken.None);
        await transaction.CommitAsync(CancellationToken.None);
        return result;
    }
}
