using StockFlow.Application.Common;

namespace StockFlow.Worker;

/// <summary>The audit trail of what the Worker does on its own, with no person behind it.</summary>
internal sealed class SystemCurrentUser : ICurrentUser
{
    public string Name => "system";
}
