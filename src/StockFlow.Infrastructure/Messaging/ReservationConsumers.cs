using Microsoft.Extensions.DependencyInjection;
using StockFlow.Application.Sales;
using StockFlow.Application.Stock;

namespace StockFlow.Infrastructure.Messaging;

public static class ReservationConsumers
{
    internal const string CreatedOrderQueue = "sales.reserve-created-order";
    internal const string PendingOrdersQueue = "sales.reserve-pending-orders";

    /// <summary>The consumers that reserve stock for new orders and for the ones waiting for it.</summary>
    public static IServiceCollection AddReservationConsumers(this IServiceCollection services) => services
        .AddEventConsumer<SalesOrderCreated, ReserveCreatedOrder>(CreatedOrderQueue)
        .AddEventConsumer<StockBecameAvailable, ReservePendingOrders>(PendingOrdersQueue);
}
