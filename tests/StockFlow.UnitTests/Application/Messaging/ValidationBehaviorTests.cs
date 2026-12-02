using FluentValidation;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Behaviors;
using StockFlow.Application.Common.Messaging;

namespace StockFlow.UnitTests.Application.Messaging;

public class ValidationBehaviorTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Handle_WithInvalidRequest_ShouldThrowWithErrorsByProperty_AndNotCallNext()
    {
        var behavior = new ValidationBehavior<Sample, string>([new NameValidator()]);
        var nextCalled = false;

        var exception = await Should.ThrowAsync<RequestValidationException>(() =>
            behavior.HandleAsync(new Sample("", 1), () => { nextCalled = true; return Task.FromResult("ok"); }, Ct));

        exception.Errors.Keys.ShouldBe(["Name"]);
        exception.Code.ShouldBe("request.validation");
        nextCalled.ShouldBeFalse();
    }

    [Fact]
    public async Task Handle_WithValidRequest_ShouldCallNext()
    {
        var behavior = new ValidationBehavior<Sample, string>([new NameValidator(), new QuantityValidator()]);

        var response = await behavior.HandleAsync(new Sample("abc", 1), () => Task.FromResult("ok"), Ct);

        response.ShouldBe("ok");
    }

    [Fact]
    public async Task Handle_WithoutValidators_ShouldCallNext()
    {
        var behavior = new ValidationBehavior<Sample, string>([]);

        var response = await behavior.HandleAsync(new Sample("", -1), () => Task.FromResult("ok"), Ct);

        response.ShouldBe("ok");
    }

    [Fact]
    public async Task Handle_WithSeveralValidators_ShouldMergeErrors()
    {
        var behavior = new ValidationBehavior<Sample, string>([new NameValidator(), new QuantityValidator()]);

        var exception = await Should.ThrowAsync<RequestValidationException>(() =>
            behavior.HandleAsync(new Sample("", 0), () => Task.FromResult("ok"), Ct));

        exception.Errors.Keys.ShouldBe(["Name", "Quantity"], ignoreOrder: true);
        exception.Errors["Name"].Length.ShouldBe(2);
    }

    public sealed record Sample(string Name, int Quantity) : IRequest<string>;

    private sealed class NameValidator : AbstractValidator<Sample>
    {
        public NameValidator() => RuleFor(s => s.Name).NotEmpty();
    }

    private sealed class QuantityValidator : AbstractValidator<Sample>
    {
        public QuantityValidator()
        {
            RuleFor(s => s.Quantity).GreaterThan(0);
            RuleFor(s => s.Name).Must(name => name.Length > 1).WithMessage("'Name' is too short.");
        }
    }
}
