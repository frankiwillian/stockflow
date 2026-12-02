using FluentValidation;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;
using StockFlow.Domain.Purchasing;

namespace StockFlow.Application.Purchasing;

/// <summary>Purchase suggestions, newest first, optionally of one status only.</summary>
public sealed record ListPurchaseSuggestionsQuery(PurchaseSuggestionStatus? Status, int Page, int PageSize)
    : IQuery<PagedResult<PurchaseSuggestionResponse>>, IPagedRequest;

public sealed class ListPurchaseSuggestionsQueryValidator : AbstractValidator<ListPurchaseSuggestionsQuery>
{
    public ListPurchaseSuggestionsQueryValidator()
    {
        Include(new PagingValidator());
        RuleFor(q => q.Status).IsInEnum();
    }
}

internal sealed class ListPurchaseSuggestionsHandler(IPurchaseSuggestionRepository suggestions)
    : IQueryHandler<ListPurchaseSuggestionsQuery, PagedResult<PurchaseSuggestionResponse>>
{
    public async Task<PagedResult<PurchaseSuggestionResponse>> HandleAsync(
        ListPurchaseSuggestionsQuery request,
        CancellationToken cancellationToken)
    {
        var result = await suggestions.ListAsync(request.Status, request.ToPageRequest(), cancellationToken);
        return result.Map(PurchaseSuggestionResponse.From);
    }
}
