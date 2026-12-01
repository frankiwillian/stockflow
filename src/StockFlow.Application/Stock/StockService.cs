using StockFlow.Application.Common;
using StockFlow.Application.Products;
using StockFlow.Domain.Stock;

namespace StockFlow.Application.Stock;

public sealed class StockService(IStockRepository stock, IUnitOfWork unitOfWork, ICurrentUser currentUser, TimeProvider clock)
{
    public async Task<MovementRegisteredResponse> RegisterMovementAsync(
        Guid productId,
        RegisterMovementRequest request,
        CancellationToken cancellationToken)
    {
        var item = await GetItemAsync(productId, cancellationToken);
        var user = currentUser.Name;
        var now = clock.GetUtcNow();

        var movement = request.Type switch
        {
            StockMovementType.Inbound => item.Receive(request.Quantity, user, now, request.Reason, request.SourceDocument),
            StockMovementType.Outbound => item.Issue(request.Quantity, user, now, request.Reason, request.SourceDocument),
            StockMovementType.Adjustment => item.Adjust(request.Quantity, user, now, request.Reason!, request.SourceDocument),
            _ => throw new ArgumentOutOfRangeException(nameof(request), request.Type, "Unknown movement type."),
        };

        stock.AddMovement(movement);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new MovementRegisteredResponse(StockMovementResponse.From(movement), StockBalanceResponse.From(item));
    }

    public async Task<StockBalanceResponse> GetBalanceAsync(Guid productId, CancellationToken cancellationToken) =>
        StockBalanceResponse.From(await GetItemAsync(productId, cancellationToken));

    public async Task<PagedResult<StockMovementResponse>> GetHistoryAsync(
        Guid productId,
        PageRequest page,
        CancellationToken cancellationToken)
    {
        // Distinguishes "unknown product" (404) from "no movements yet" (empty page).
        var item = await GetItemAsync(productId, cancellationToken);

        var result = await stock.ListMovementsAsync(item.Id, page, cancellationToken);
        return result.Map(StockMovementResponse.From);
    }

    // Every product gets its stock item on creation, so a missing item means a missing product.
    private async Task<StockItem> GetItemAsync(Guid productId, CancellationToken cancellationToken) =>
        await stock.GetByProductIdAsync(productId, cancellationToken) ?? throw ProductErrors.NotFound(productId);
}
