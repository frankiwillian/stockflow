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
builder.Services.AddOutboxPublisher();

// One after the other, the waits for the work in progress could pass the 30 s that the host gives to a stop.
builder.Services.Configure<HostOptions>(options => options.ServicesStopConcurrently = true);

var host = builder.Build();

// Fail fast on a missing setting. A broker or database that is only down is different: the Worker waits.
var configuration = host.Services.GetRequiredService<IConfiguration>();
configuration.ValidateRabbitMqConnectionString();
StockFlow.Infrastructure.DependencyInjection.GetConnectionString(configuration);

await host.RunAsync();
