using Microsoft.AspNetCore.Http.HttpResults;
using StockFlow.Api.Auth;
using StockFlow.Application.Common;
using StockFlow.Application.Common.Messaging;
using StockFlow.Application.Products;

namespace StockFlow.Api.Endpoints;

// Validation runs in the Application pipeline (ValidationBehavior); ProducesValidationProblem documents its 400.
internal static class ProductEndpoints
{
    public static IEndpointRouteBuilder MapProductEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/products").WithTags("Products");

        group.MapPost("/", CreateAsync)
            .WithName("CreateProduct")
            .RequirePolicy(Policies.ManageProducts)
            .WithSummary("Creates a product and its stock with zero balance.")
            .WithDescription("The SKU is stored in upper case and must be unique (409 `product.duplicate_sku` when it already exists).")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapGet("/", ListAsync)
            .WithName("ListProducts")
            .RequirePolicy(Policies.Read)
            .WithSummary("Lists products ordered by SKU.")
            .WithDescription("`search` matches part of the name or the exact SKU (up to 200 characters). " +
                "`X-Cache` says if the answer came from the cache (`HIT`) or from the database (`MISS`).")
            .ProducesValidationProblem();

        group.MapGet("/{id:guid}", GetAsync)
            .WithName("GetProduct")
            .RequirePolicy(Policies.Read)
            .WithSummary("Gets one product.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPut("/{id:guid}", UpdateAsync)
            .WithName("UpdateProduct")
            .RequirePolicy(Policies.ManageProducts)
            .WithSummary("Updates a product. The SKU never changes.")
            .WithDescription("PUT semantics: an omitted optional field goes back to its default.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapDelete("/{id:guid}", DeleteAsync)
            .WithName("DeleteProduct")
            .RequirePolicy(Policies.ManageProducts)
            .WithSummary("Deletes a product that never had stock movements.")
            .WithDescription("Products with movements answer 409 `product.has_movements`, to keep the audit trail, and with an approved " +
                "purchase, `product.has_approved_purchase`, because the goods may be on their way. Other suggestions go with the product.")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return app;
    }

    private static async Task<Created<ProductResponse>> CreateAsync(
        CreateProductRequest request,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var product = await sender.SendAsync(request.ToCommand(), cancellationToken);
        return TypedResults.Created($"/api/products/{product.Id}", product);
    }

    private static Task<PagedResult<ProductResponse>> ListAsync(
        [AsParameters] PageRequest page,
        string? search,
        ISender sender,
        CancellationToken cancellationToken) =>
        sender.SendAsync(new ListProductsQuery(search, page.Page, page.PageSize), cancellationToken);

    private static Task<ProductResponse> GetAsync(Guid id, ISender sender, CancellationToken cancellationToken) =>
        sender.SendAsync(new GetProductQuery(id), cancellationToken);

    private static Task<ProductResponse> UpdateAsync(
        Guid id,
        UpdateProductRequest request,
        ISender sender,
        CancellationToken cancellationToken) =>
        sender.SendAsync(request.ToCommand(id), cancellationToken);

    private static async Task<NoContent> DeleteAsync(Guid id, ISender sender, CancellationToken cancellationToken)
    {
        await sender.SendAsync(new DeleteProductCommand(id), cancellationToken);
        return TypedResults.NoContent();
    }
}
