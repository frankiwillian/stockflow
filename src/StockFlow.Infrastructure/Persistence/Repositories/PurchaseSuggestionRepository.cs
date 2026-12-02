using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Common;
using StockFlow.Application.Purchasing;
using StockFlow.Domain.Purchasing;

namespace StockFlow.Infrastructure.Persistence.Repositories;

internal sealed class PurchaseSuggestionRepository(StockFlowDbContext context) : IPurchaseSuggestionRepository
{
    public Task<PurchaseSuggestion?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        context.PurchaseSuggestions.SingleOrDefaultAsync(s => s.Id == id, cancellationToken);

    public Task<bool> HasOpenAsync(Guid productId, CancellationToken cancellationToken) =>
        context.PurchaseSuggestions.AnyAsync(
            s => s.ProductId == productId && s.Status == PurchaseSuggestionStatus.Open, cancellationToken);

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
}
