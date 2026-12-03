using System.Diagnostics;
using Hangfire;
using Microsoft.Extensions.Logging;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;
using StockFlow.Application.Replenishment;
using StockFlow.Application.Users;

namespace StockFlow.Infrastructure.Jobs;

/// <summary>
/// The nightly recalculation (ADR 0011). Hangfire stores the names of this type and of its methods, so renaming
/// them breaks the jobs that are waiting.
/// </summary>
internal sealed partial class RecalculationJobs(
    ICompanyRepository companies,
    TenantContext tenant,
    ISender sender,
    IBackgroundJobClient jobs,
    ILogger<RecalculationJobs> logger)
{
    /// <summary>One job per company, so the failure of one neither stops nor repeats the others.</summary>
    [JobDisplayName("Recalculate every company")]
    [AutomaticRetry(Attempts = 5, DelaysInSeconds = [10, 60, 300, 900, 1800])]
    public async Task RecalculateAllAsync(CancellationToken cancellationToken)
    {
        var companyIds = await companies.ListIdsAsync(cancellationToken);
        foreach (var companyId in companyIds)
        {
            jobs.Enqueue<RecalculationJobs>(job => job.RecalculateCompanyAsync(companyId, CancellationToken.None));
        }

        LogStarted(logger, companyIds.Count);
    }

    /// <summary>Two runs of the same company wait for each other, up to a minute. After that, the second is tried again later.</summary>
    [JobDisplayName("Recalculate company {0}")]
    [DisableConcurrentExecution("recalculate-company:{0}", 60)]
    [AutomaticRetry(Attempts = 5, DelaysInSeconds = [10, 60, 300, 900, 1800])]
    public async Task RecalculateCompanyAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();

        // The scope of this run, which Hangfire creates, works for this company only.
        tenant.Set(companyId);
        var result = await sender.SendAsync(new RecalculateReplenishmentCommand(), cancellationToken);

        var elapsed = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        LogRecalculated(logger, companyId, result.ProductsCalculated, result.SuggestionsCreated, elapsed);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Nightly recalculation started for {CompanyCount} companies")]
    private static partial void LogStarted(ILogger logger, int companyCount);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Recalculated company {CompanyId}: {ProductCount} products and {SuggestionCount} new purchase suggestions in {ElapsedMilliseconds:0} ms")]
    private static partial void LogRecalculated(
        ILogger logger, Guid companyId, int productCount, int suggestionCount, double elapsedMilliseconds);
}
