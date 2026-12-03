using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Users;
using StockFlow.Domain.Companies;

namespace StockFlow.Infrastructure.Persistence.Repositories;

internal sealed class CompanyRepository(StockFlowDbContext context) : ICompanyRepository
{
    public Task<Company?> GetByNameAsync(string name, CancellationToken cancellationToken) =>
        context.Companies.SingleOrDefaultAsync(c => c.Name == name, cancellationToken);

    public async Task<IReadOnlyList<Guid>> ListIdsAsync(CancellationToken cancellationToken) =>
        await context.Companies.Select(c => c.Id).ToListAsync(cancellationToken);

    public void Add(Company company) => context.Companies.Add(company);
}
