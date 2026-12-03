using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Common;
using StockFlow.Application.Purchasing;
using StockFlow.Domain.Purchasing;
using StockFlow.Domain.Stock;

namespace StockFlow.Infrastructure.Persistence.Repositories;

internal sealed class PurchaseSuggestionRepository(StockFlowDbContext context) : IPurchaseSuggestionRepository
{
    // MAX compares instants, whatever the offset. Goods arrive with an inbound movement or a positive adjustment.
    private const string HistorySql =
        """
        WITH Suggestions AS
        (
            SELECT ProductId, MAX(IIF([Status] = @Open, 1, 0)) AS OpenCount, MAX(DecidedAt) AS LastDecidedAt
            FROM PurchaseSuggestions
            WHERE TenantId = @TenantId
            GROUP BY ProductId
        ),
        Arrivals AS
        (
            SELECT ProductId, MAX(OccurredAt) AS LastArrivalAt
            FROM StockMovements
            WHERE TenantId = @TenantId AND [Type] IN (@Inbound, @Adjustment) AND Quantity > 0
            GROUP BY ProductId
        )
        SELECT s.ProductId, s.OpenCount, s.LastDecidedAt, a.LastArrivalAt
        FROM Suggestions AS s
        LEFT JOIN Arrivals AS a ON a.ProductId = s.ProductId;
        """;

    public Task<PurchaseSuggestion?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        context.PurchaseSuggestions.SingleOrDefaultAsync(s => s.Id == id, cancellationToken);

    public Task<bool> HasOpenAsync(Guid productId, CancellationToken cancellationToken) =>
        context.PurchaseSuggestions.AnyAsync(
            s => s.ProductId == productId && s.Status == PurchaseSuggestionStatus.Open, cancellationToken);

    public Task<bool> HasApprovedAsync(Guid productId, CancellationToken cancellationToken) =>
        context.PurchaseSuggestions.AnyAsync(
            s => s.ProductId == productId && s.Status == PurchaseSuggestionStatus.Approved, cancellationToken);

    public async Task<IReadOnlyList<Guid>> ListSuggestedAfterAsync(
        IReadOnlyCollection<Guid> productIds,
        DateTimeOffset moment,
        CancellationToken cancellationToken) =>
        await context.PurchaseSuggestions
            .Where(s => productIds.Contains(s.ProductId) && s.CreatedAt > moment)
            .Select(s => s.ProductId)
            .Distinct()
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, PurchaseHistory>> ListHistoryAsync(CancellationToken cancellationToken)
    {
        var parameters = new
        {
            Open = (byte)PurchaseSuggestionStatus.Open,
            Inbound = (byte)StockMovementType.Inbound,
            Adjustment = (byte)StockMovementType.Adjustment,
        };
        var rows = await context.QueryWithDapperAsync<HistoryRow>(HistorySql, parameters, cancellationToken);

        return rows.ToDictionary(row => row.ProductId, row => new PurchaseHistory(row.OpenCount > 0, row.LastDecidedAt, row.LastArrivalAt));
    }

    public async Task<PagedResult<SuggestedProduct>> ListAsync(
        PurchaseSuggestionStatus? status,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        var query = context.PurchaseSuggestions.AsNoTracking();
        if (status is not null)
        {
            query = query.Where(s => s.Status == status);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(s => s.CreatedAt)
            .ThenByDescending(s => s.Id)
            .Skip(page.Skip)
            .Take(page.PageSize)
            .Join(
                context.Products,
                suggestion => suggestion.ProductId,
                product => product.Id,
                (suggestion, product) => new { suggestion, product })
            // Again after the join, which does not keep the order of the page.
            .OrderByDescending(row => row.suggestion.CreatedAt)
            .ThenByDescending(row => row.suggestion.Id)
            .Select(row => new SuggestedProduct(row.suggestion, row.product))
            .ToListAsync(cancellationToken);

        return new PagedResult<SuggestedProduct>(items, page.Page, page.PageSize, total);
    }

    public void Add(PurchaseSuggestion suggestion) => context.PurchaseSuggestions.Add(suggestion);

    private sealed record HistoryRow(Guid ProductId, int OpenCount, DateTimeOffset? LastDecidedAt, DateTimeOffset? LastArrivalAt);
}
