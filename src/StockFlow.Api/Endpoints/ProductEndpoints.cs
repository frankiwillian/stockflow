using Microsoft.AspNetCore.Http.HttpResults;
using StockFlow.Api.Validation;
using StockFlow.Application.Common;
using StockFlow.Application.Products;

namespace StockFlow.Api.Endpoints;

internal static class ProductEndpoints
{
    public static IEndpointRouteBuilder MapProductEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/products").WithTags("Products");

        group.MapPost("/", CreateAsync)
            .WithName("CreateProduct")
            .Validate<CreateProductRequest>()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapGet("/", ListAsync)
            .WithName("ListProducts")
            .Validate<PageRequest>();

        group.MapGet("/{id:guid}", GetAsync)
            .WithName("GetProduct")
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPut("/{id:guid}", UpdateAsync)
            .WithName("UpdateProduct")
            .Validate<UpdateProductRequest>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapDelete("/{id:guid}", DeleteAsync)
            .WithName("DeleteProduct")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return app;
    }

    /// <summary>Creates a product and its stock with zero balance.</summary>
    /// <remarks>The SKU is stored in upper case and must be unique (409 when it already exists).</remarks>
    private static async Task<Created<ProductResponse>> CreateAsync(
        CreateProductRequest request,
        ProductService products,
        CancellationToken cancellationToken)
    {
        var product = await products.CreateAsync(request, cancellationToken);
        return TypedResults.Created($"/api/products/{product.Id}", product);
    }

    /// <summary>Lists products ordered by SKU.</summary>
    /// <param name="page">Page number and size.</param>
    /// <param name="search">Part of the name, or the exact SKU.</param>
    /// <param name="products">Product use cases.</param>
    /// <param name="cancellationToken">Request cancellation.</param>
    private static Task<PagedResult<ProductResponse>> ListAsync(
        [AsParameters] PageRequest page,
        string? search,
        ProductService products,
        CancellationToken cancellationToken) =>
        products.ListAsync(search, page, cancellationToken);

    /// <summary>Gets one product.</summary>
    private static Task<ProductResponse> GetAsync(Guid id, ProductService products, CancellationToken cancellationToken) =>
        products.GetAsync(id, cancellationToken);

    /// <summary>Updates a product. The SKU never changes.</summary>
    private static Task<ProductResponse> UpdateAsync(
        Guid id,
        UpdateProductRequest request,
        ProductService products,
        CancellationToken cancellationToken) =>
        products.UpdateAsync(id, request, cancellationToken);

    /// <summary>Deletes a product that never had stock movements (409 otherwise, to keep the audit trail).</summary>
    private static async Task<NoContent> DeleteAsync(Guid id, ProductService products, CancellationToken cancellationToken)
    {
        await products.DeleteAsync(id, cancellationToken);
        return TypedResults.NoContent();
    }
}
