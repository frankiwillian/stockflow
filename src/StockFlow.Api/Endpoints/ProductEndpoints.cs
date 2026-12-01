using Microsoft.AspNetCore.Http.HttpResults;
using StockFlow.Api.Validation;
using StockFlow.Application.Common;
using StockFlow.Application.Products;

namespace StockFlow.Api.Endpoints;

internal static class ProductEndpoints
{
    private const int MaxSearchLength = 200;

    public static IEndpointRouteBuilder MapProductEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/products").WithTags("Products");

        group.MapPost("/", CreateAsync)
            .WithName("CreateProduct")
            .WithSummary("Creates a product and its stock with zero balance.")
            .WithDescription("The SKU is stored in upper case and must be unique (409 `product.duplicate_sku` when it already exists).")
            .Validate<CreateProductRequest>()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapGet("/", ListAsync)
            .WithName("ListProducts")
            .WithSummary("Lists products ordered by SKU.")
            .WithDescription("`search` matches part of the name or the exact SKU (up to 200 characters).")
            .Validate<PageRequest>();

        group.MapGet("/{id:guid}", GetAsync)
            .WithName("GetProduct")
            .WithSummary("Gets one product.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPut("/{id:guid}", UpdateAsync)
            .WithName("UpdateProduct")
            .WithSummary("Updates a product. The SKU never changes.")
            .WithDescription("PUT semantics: an omitted optional field goes back to its default.")
            .Validate<UpdateProductRequest>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapDelete("/{id:guid}", DeleteAsync)
            .WithName("DeleteProduct")
            .WithSummary("Deletes a product that never had stock movements.")
            .WithDescription("Products with movements answer 409 `product.has_movements`, to keep the audit trail.")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return app;
    }

    private static async Task<Created<ProductResponse>> CreateAsync(
        CreateProductRequest request,
        ProductService products,
        CancellationToken cancellationToken)
    {
        var product = await products.CreateAsync(request, cancellationToken);
        return TypedResults.Created($"/api/products/{product.Id}", product);
    }

    private static async Task<Results<Ok<PagedResult<ProductResponse>>, ValidationProblem>> ListAsync(
        [AsParameters] PageRequest page,
        string? search,
        ProductService products,
        CancellationToken cancellationToken)
    {
        if (search?.Length > MaxSearchLength)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["search"] = [$"'search' must be {MaxSearchLength} characters or fewer."],
            });
        }

        return TypedResults.Ok(await products.ListAsync(search, page, cancellationToken));
    }

    private static Task<ProductResponse> GetAsync(Guid id, ProductService products, CancellationToken cancellationToken) =>
        products.GetAsync(id, cancellationToken);

    private static Task<ProductResponse> UpdateAsync(
        Guid id,
        UpdateProductRequest request,
        ProductService products,
        CancellationToken cancellationToken) =>
        products.UpdateAsync(id, request, cancellationToken);

    private static async Task<NoContent> DeleteAsync(Guid id, ProductService products, CancellationToken cancellationToken)
    {
        await products.DeleteAsync(id, cancellationToken);
        return TypedResults.NoContent();
    }
}
