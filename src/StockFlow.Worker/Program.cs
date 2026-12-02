using StockFlow.Application;
using StockFlow.Application.Common;
using StockFlow.Infrastructure;
using StockFlow.Infrastructure.Messaging;
using StockFlow.Worker;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure();
builder.Services.AddSingleton<ICurrentUser, SystemCurrentUser>();

// Each consumer is registered here with AddEventConsumer<TEvent, TConsumer>("queue-name").
builder.Services.AddEventConsumers();

var host = builder.Build();

// Fail fast on a missing setting. A broker that is only down is different: the Worker waits for it.
host.Services.GetRequiredService<IConfiguration>().ValidateRabbitMqConnectionString();

await host.RunAsync();
