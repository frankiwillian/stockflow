using StockFlow.Domain.Common;

namespace StockFlow.Domain.Companies;

/// <summary>A customer of the system. Products, stock, orders and purchases belong to one, and only its users see them.</summary>
public sealed class Company
{
    public const int NameMaxLength = 200;

    private Company(Guid id, string name, DateTimeOffset createdAt)
    {
        Id = id;
        Name = name;
        CreatedAt = createdAt;
    }

    // Used by EF Core to materialize the entity; values are set through the backing fields.
    private Company() => Name = string.Empty;

    public Guid Id { get; }

    /// <summary>Unique in the system.</summary>
    public string Name { get; }

    public DateTimeOffset CreatedAt { get; }

    public static Company Create(string name, DateTimeOffset createdAt)
    {
        var normalized = NormalizeName(name);
        return normalized.Length is 0 or > NameMaxLength
            ? throw new DomainException("company.invalid_name", $"Company name is required and has at most {NameMaxLength} characters.")
            : new Company(Guid.CreateVersion7(), normalized, createdAt);
    }

    public static string NormalizeName(string? name) => name?.Trim() ?? string.Empty;
}
