namespace StockFlow.Application.Users;

/// <summary>Length is what makes a password hard to guess, so there is no rule about symbols.</summary>
public static class PasswordRules
{
    public const int MinLength = 12;

    /// <summary>The hash has a fixed cost, but reading a huge password does not.</summary>
    public const int MaxLength = 128;
}
