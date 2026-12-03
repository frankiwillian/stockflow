using FluentValidation.TestHelper;
using StockFlow.Application.Users;

namespace StockFlow.UnitTests.Application.Users;

public class UserValidatorTests
{
    [Fact]
    public void Login_WithNameAndPassword_ShouldPass() =>
        new LoginCommandValidator().TestValidate(new LoginCommand("gestor", "x")).ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Login_WithMissingOrHugeValues_ShouldFail()
    {
        foreach (var command in new[] { new LoginCommand("", " "), new LoginCommand(new string('a', 101), new string('a', 129)) })
        {
            var result = new LoginCommandValidator().TestValidate(command);

            result.ShouldHaveValidationErrorFor(c => c.UserName);
            result.ShouldHaveValidationErrorFor(c => c.Password);
        }
    }

    [Fact]
    public void Refresh_WithoutToken_ShouldFail() =>
        new RefreshSessionCommandValidator().TestValidate(new RefreshSessionCommand(""))
            .ShouldHaveValidationErrorFor(c => c.RefreshToken);

    [Theory]
    [InlineData(11, false)]
    [InlineData(12, true)]
    [InlineData(128, true)]
    [InlineData(129, false)]
    public void FirstManager_ShouldCheckTheLengthOfThePassword(int length, bool valid) =>
        new CreateFirstManagerCommandValidator().TestValidate(new CreateFirstManagerCommand("Loja Centro", "ana", new string('x', length)))
            .IsValid.ShouldBe(valid);
}
