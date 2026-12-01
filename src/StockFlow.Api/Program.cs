using System.Text.Json.Serialization;
using StockFlow.Api.Endpoints;
using StockFlow.Api.Errors;
using StockFlow.Api.Users;
using StockFlow.Application;
using StockFlow.Application.Common;
using StockFlow.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddApplication();
builder.Services.AddInfrastructure();
builder.Services.AddSingleton<ICurrentUser, AnonymousCurrentUser>();

var app = builder.Build();

// Fail fast with a clear message instead of on the first request.
StockFlow.Infrastructure.DependencyInjection.GetConnectionString(app.Configuration);

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    await app.Services.MigrateDatabaseAsync(app.Lifetime.ApplicationStopping);
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "StockFlow API");
        options.RoutePrefix = "swagger";
    });
    app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();
}

app.UseHttpsRedirection();

app.MapProductEndpoints();
app.MapStockEndpoints();

await app.RunAsync();
