using StockFlow.Api.Auth;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;
using StockFlow.Application.Reports;

namespace StockFlow.Api.Endpoints;

// Validation runs in the Application pipeline (ValidationBehavior); ProducesValidationProblem documents its 400.
internal static class ReportEndpoints
{
    public static IEndpointRouteBuilder MapReportEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/reports").WithTags("Reports");

        group.MapGet("/abc", GetAbcAsync)
            .WithName("GetAbcReport")
            .RequirePolicy(Policies.ViewReports)
            .WithSummary("Ranks the products by consumption value in the last 12 months (ABC curve).")
            .WithDescription(
                "Consumption value is the quantity shipped in sales orders × the current unit cost, today included. " +
                "The class comes from the percentage accumulated before the product: below 80% is `A`, below 95% is `B` " +
                "and the rest is `C`, so the product that crosses a line stays in the higher class. " +
                "Products without sales are always `C`. `classes` sums up every product, not only the page. " +
                "`X-Cache` says if the answer came from the cache (`HIT`) or from the database (`MISS`).")
            .ProducesValidationProblem();

        return app;
    }

    private static Task<AbcReportResponse> GetAbcAsync(
        [AsParameters] PageRequest page,
        ISender sender,
        CancellationToken cancellationToken) =>
        sender.SendAsync(new GetAbcReportQuery(page.Page, page.PageSize), cancellationToken);
}
