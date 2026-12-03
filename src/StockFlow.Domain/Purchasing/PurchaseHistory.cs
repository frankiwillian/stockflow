namespace StockFlow.Domain.Purchasing;

/// <summary>What was already suggested and decided of one product, to tell if its shortage is a new one.</summary>
/// <param name="HasOpen">A suggestion is waiting for the buyer.</param>
/// <param name="LastDecidedAt">When the buyer last approved or rejected one. Null if never.</param>
/// <param name="LastArrivalAt">Last inbound movement or positive adjustment. Null if goods never arrived.</param>
public sealed record PurchaseHistory(bool HasOpen, DateTimeOffset? LastDecidedAt, DateTimeOffset? LastArrivalAt)
{
    public static readonly PurchaseHistory None = new(HasOpen: false, LastDecidedAt: null, LastArrivalAt: null);

    /// <summary>
    /// A decision holds until goods arrive: before that it is the same shortage, with the purchase on its way or
    /// that the buyer does not want.
    /// </summary>
    public bool AllowsSuggestion => !HasOpen && (LastDecidedAt is null || LastArrivalAt > LastDecidedAt);
}
