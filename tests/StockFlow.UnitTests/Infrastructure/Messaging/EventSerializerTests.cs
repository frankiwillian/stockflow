using System.Text;
using StockFlow.Application.Common.Events;
using StockFlow.Infrastructure.Messaging;

namespace StockFlow.UnitTests.Infrastructure.Messaging;

public enum SamplePriority
{
    Low,
    High,
}

public sealed record SampleEvent(Guid EventId, DateTimeOffset OccurredAt, string Name, SamplePriority Priority) : IIntegrationEvent
{
    public static string EventType => "sample.happened";
}

public class EventSerializerTests
{
    private static readonly SampleEvent Sample = new(
        Guid.Parse("0f8fad5b-d9cb-469f-a165-70867728950e"),
        new DateTimeOffset(2026, 12, 2, 10, 30, 0, TimeSpan.Zero),
        "Parafuso",
        SamplePriority.High);

    [Fact]
    public void Deserialize_OfASerializedEvent_ShouldReturnAnEqualEvent() =>
        EventSerializer.Deserialize<SampleEvent>(EventSerializer.Serialize(Sample)).ShouldBe(Sample);

    [Fact]
    public void Serialize_ShouldUseCamelCaseAndEnumNames()
    {
        var json = Encoding.UTF8.GetString(EventSerializer.Serialize(Sample));

        json.ShouldContain("\"eventId\":\"0f8fad5b-d9cb-469f-a165-70867728950e\"");
        json.ShouldContain("\"priority\":\"High\"");
    }

    [Fact]
    public void Deserialize_WithAnUnknownField_ShouldIgnoreIt()
    {
        // A newer publisher may add fields before every consumer is updated.
        var json = Encoding.UTF8.GetString(EventSerializer.Serialize(Sample)).Replace("{", "{\"addedLater\":1,", StringComparison.Ordinal);

        EventSerializer.Deserialize<SampleEvent>(Encoding.UTF8.GetBytes(json)).ShouldBe(Sample);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"eventId":"0f8fad5b-d9cb-469f-a165-70867728950e","occurredAt":"2026-12-02T10:30:00Z","name":null,"priority":"High"}""")]
    [InlineData("""{"eventId":"0f8fad5b-d9cb-469f-a165-70867728950e","occurredAt":"2026-12-02T10:30:00Z","priority":"High"}""")]
    public void Deserialize_WithAnInvalidBody_ShouldThrowUnreadable(string body) =>
        Should.Throw<UnreadableEventException>(() => EventSerializer.Deserialize<SampleEvent>(Encoding.UTF8.GetBytes(body)));
}
