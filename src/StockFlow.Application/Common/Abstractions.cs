namespace StockFlow.Application.Common;

/// <summary>Commits the changes of one use case in a single, atomic save.</summary>
public interface IUnitOfWork
{
    /// <exception cref="ConflictException">Duplicate key or concurrent update.</exception>
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

/// <summary>Who is making the request, recorded in the audit trail.</summary>
public interface ICurrentUser
{
    string Name { get; }
}
