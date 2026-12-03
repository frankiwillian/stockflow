using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace StockFlow.Api.Endpoints;

internal static class OpenApiEnums
{
    /// <summary>
    /// Keeps null out of the values of an enum. The schema is shared, so one optional field would make every other
    /// field of the same enum accept null too. The optional field says by itself that it can be null.
    /// </summary>
    public static OpenApiOptions KeepNullOutOfEnums(this OpenApiOptions options) =>
        options.AddSchemaTransformer((schema, context, _) =>
        {
            if (Nullable.GetUnderlyingType(context.JsonTypeInfo.Type) is { IsEnum: true } && schema.Enum is { } values)
            {
                schema.Enum = [.. values.Where(value => value is not null && !value.IsJsonNullSentinel())];
            }

            return Task.CompletedTask;
        });
}
