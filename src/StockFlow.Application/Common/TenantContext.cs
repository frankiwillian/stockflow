namespace StockFlow.Application.Common;

/// <summary>
/// The company that owns the data of the current request or message. One per DI scope: the host sets it from the
/// access token or from the event, never from something the caller chooses. Without it, reading or saving the data
/// of a company fails.
/// </summary>
public sealed class TenantContext
{
    private Guid? _tenantId;

    /// <exception cref="InvalidOperationException">The scope has no company.</exception>
    public Guid TenantId => _tenantId
        ?? throw new InvalidOperationException("There is no company in this scope, so the data of companies is out of reach.");

    /// <exception cref="InvalidOperationException">The scope already works for another company.</exception>
    public void Set(Guid tenantId)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(tenantId, Guid.Empty);
        if (_tenantId is { } current && current != tenantId)
        {
            throw new InvalidOperationException("This scope already works for another company.");
        }

        _tenantId = tenantId;
    }
}
