namespace StockFlow.Application.Common.Messaging;

/// <summary>A use case sent through <see cref="ISender"/>, answered by exactly one handler.</summary>
/// <typeparam name="TResponse">What the handler returns.</typeparam>
#pragma warning disable CA1040 // Marker interface: the type parameter ties each request to its response.
public interface IRequest<TResponse>
#pragma warning restore CA1040
{
}

/// <summary>A request that changes state. Its handler commits through <see cref="IUnitOfWork"/>.</summary>
public interface ICommand<TResponse> : IRequest<TResponse>
{
}

/// <summary>A command with nothing to return.</summary>
public interface ICommand : ICommand<Unit>
{
}

/// <summary>A request that only reads. Its handler never saves changes.</summary>
public interface IQuery<TResponse> : IRequest<TResponse>
{
}

/// <summary>The "no value" response of an <see cref="ICommand"/>.</summary>
public readonly record struct Unit
{
    public static readonly Unit Value;
}
