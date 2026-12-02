using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.Application.Common.Events;
using StockFlow.Infrastructure.Messaging;

namespace StockFlow.UnitTests.Infrastructure.Messaging;

public class MessagingRegistrationTests
{
    private sealed class SampleConsumer : IEventConsumer<SampleEvent>
    {
        public Task ConsumeAsync(SampleEvent integrationEvent, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private static IConfiguration Configuration(string? connectionString) => new ConfigurationBuilder()
        .AddInMemoryCollection([new("ConnectionStrings:RabbitMQ", connectionString)])
        .Build();

    [Fact]
    public void AddEventConsumer_WithAQueueAlreadyInUse_ShouldThrow()
    {
        // Two consumers on one queue would split the events between them instead of each getting all.
        var services = new ServiceCollection().AddEventConsumer<SampleEvent, SampleConsumer>("stock");

        Should.Throw<InvalidOperationException>(() => services.AddEventConsumer<SampleEvent, SampleConsumer>("stock"))
            .Message.ShouldContain("stock");
    }

    [Fact]
    public void AddEventConsumer_WithDifferentQueues_ShouldRegisterBoth() =>
        new ServiceCollection()
            .AddEventConsumer<SampleEvent, SampleConsumer>("stock")
            .AddEventConsumer<SampleEvent, SampleConsumer>("purchasing")
            .Count(service => service.ServiceType == typeof(EventSubscription))
            .ShouldBe(2);

    [Theory]
    [InlineData("amqp://user:hunter2@127.0.0.1:5672/")]
    [InlineData("amqps://user:hunter2@broker.example/vhost")]
    [InlineData("amqp://user:with:colon@127.0.0.1:5672/")]
    public void ValidateRabbitMqConnectionString_WithAnAmqpAddress_ShouldPass(string connectionString) =>
        Should.NotThrow(() => Configuration(connectionString).ValidateRabbitMqConnectionString());

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("127.0.0.1:5672")]
    [InlineData("http://user:hunter2@127.0.0.1:5672/")]
    [InlineData("amqp://user:hunter2@127.0.0.1:5672/two/segments")]
    public void ValidateRabbitMqConnectionString_WithAnythingElse_ShouldNameTheKeyAndHideTheValue(string? connectionString)
    {
        var message = Should.Throw<InvalidOperationException>(
            () => Configuration(connectionString).ValidateRabbitMqConnectionString()).Message;

        message.ShouldContain("ConnectionStrings:RabbitMQ");
        message.ShouldNotContain("hunter2");
    }
}
