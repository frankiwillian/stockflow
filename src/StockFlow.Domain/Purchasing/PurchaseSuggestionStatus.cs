namespace StockFlow.Domain.Purchasing;

/// <summary>Open → Approved or Rejected. A decision is final.</summary>
public enum PurchaseSuggestionStatus
{
    /// <summary>Waiting for the buyer. A product has at most one.</summary>
    Open = 1,

    /// <summary>The buyer will buy it. The goods enter stock later, as an inbound movement.</summary>
    Approved = 2,

    /// <summary>The buyer will not buy it.</summary>
    Rejected = 3,
}
