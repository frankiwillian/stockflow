using StockFlow.Domain.Companies;

namespace StockFlow.Application.Users;

internal static class CompanyFinder
{
    /// <summary>The company with that name, or a new one waiting for the unit of work.</summary>
    public static async Task<Company> GetOrAddAsync(
        this ICompanyRepository companies,
        string name,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (await companies.GetByNameAsync(Company.NormalizeName(name), cancellationToken) is { } existing)
        {
            return existing;
        }

        var company = Company.Create(name, now);
        companies.Add(company);
        return company;
    }
}
