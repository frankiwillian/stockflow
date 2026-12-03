using StockFlow.Application;
using StockFlow.Application.Common;
using StockFlow.Domain.Replenishment;
using StockFlow.Infrastructure;
using StockFlow.Infrastructure.Jobs;
using StockFlow.Infrastructure.Messaging;
using StockFlow.Worker;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure();
builder.Services.AddSingleton<ICurrentUser, SystemCurrentUser>();

builder.Services.AddReservationConsumers();
builder.Services.AddPurchasingConsumers();
builder.Services.AddEventConsumers();
builder.Services.AddOutboxPublisher();
builder.Services.AddJobServer();

// One after the other, the waits for the work in progress could pass the 30 s that the host gives to a stop.
builder.Services.Configure<HostOptions>(options => options.ServicesStopConcurrently = true);

var host = builder.Build();

// Fail fast on a missing or invalid setting. A broker or database that is only down is different: the Worker waits.
var configuration = host.Services.GetRequiredService<IConfiguration>();
configuration.ValidateRabbitMqConnectionString();
StockFlow.Infrastructure.DependencyInjection.GetConnectionString(configuration);
host.Services.GetRequiredService<ReplenishmentParameters>();

await host.RunAsync();
