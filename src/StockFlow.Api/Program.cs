using System.Globalization;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Serilog;
using Serilog.Formatting.Compact;
using StockFlow.Api.Auth;
using StockFlow.Api.Demo;
using StockFlow.Api.Endpoints;
using StockFlow.Api.Errors;
using StockFlow.Api.Hosting;
using StockFlow.Api.Jobs;
using StockFlow.Api.Observability;
using StockFlow.Application;
using StockFlow.Domain.Replenishment;
using StockFlow.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Levels come from configuration; the format depends on the environment:
// readable text locally, compact JSON (one event per line) everywhere else.
builder.Services.AddSerilog((services, logger) =>
{
    logger
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext();

    if (builder.Environment.IsDevelopment())
    {
        logger.WriteTo.Console(
            outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {{CorrelationId={CorrelationId}}}{NewLine}{Exception}",
            formatProvider: CultureInfo.InvariantCulture);
    }
    else
    {
        logger.WriteTo.Console(new RenderedCompactJsonFormatter());
    }
},
// Keep the static Log.Logger untouched: each host (and each test host) uses its own logger from DI.
preserveStaticLogger: true);

builder.Services.AddOpenApi(options => options.AddAuth().KeepNullOutOfEnums());
builder.Services.AddProblemDetails(options =>
    options.CustomizeProblemDetails = context =>
    {
        if (AuthExtensions.ProblemCodeFor(context.ProblemDetails.Status) is { } code)
        {
            // The exception handler has already set a code of its own when the refusal came from the login.
            context.ProblemDetails.Extensions.TryAdd("code", code);
        }

        if (context.HttpContext.GetCorrelationId() is { } correlationId)
        {
            context.ProblemDetails.Extensions["correlationId"] = correlationId;
        }
    });
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddApplication();
builder.Services.AddInfrastructure();
builder.Services.AddApiAuth();
builder.Services.AddJobsDashboard();
builder.Services.AddSingleton<Readiness>();
builder.Services.AddPanelCors(builder.Configuration);
builder.Services.AddVisitorAddress(builder.Configuration);

var app = builder.Build();

// Fail fast with a clear message instead of on the first request.
StockFlow.Infrastructure.DependencyInjection.GetConnectionString(app.Configuration);
app.Services.GetRequiredService<ReplenishmentParameters>();
app.CheckSigningKey();

app.Services.OpenCacheConnection();

app.UseVersionHeader();
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<CacheHeaderMiddleware>();
app.UseSerilogRequestLogging(options =>
{
    options.Logger = app.Services.GetRequiredService<Serilog.ILogger>();
    options.GetLevel = RequestLogLevel.For;
});
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.HasTestUsers())
{
    await app.Services.MigrateDatabaseAsync(app.Lifetime.ApplicationStopping);
    await app.CreateTestUsersAsync();
    await app.LoadDemoDataAsync();

    app.MapOpenApi().AllowAnonymous();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "StockFlow API");
        options.RoutePrefix = "swagger";
        options.EnablePersistAuthorization();
    });
    app.MapGet("/", () => Results.Redirect("/swagger")).AllowAnonymous().ExcludeFromDescription();
}
else
{
    await app.LoadDemoDataAsync();
    await app.CreateFirstManagerAsync();
}

// Probes from containers and orchestrators speak plain HTTP: a 307 would fail them.
app.UseWhen(context => !context.Request.Path.StartsWithSegments(RequestLogLevel.HealthPath), branch => branch.UseHttpsRedirection());

app.UseCors();
// Behind a proxy, ASPNETCORE_FORWARDEDHEADERS_ENABLED=true makes the login limit see the address of each visitor
// (VisitorAddress).
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks(RequestLogLevel.LivePath, new HealthCheckOptions { Predicate = _ => false, ResponseWriter = HealthResponseWriter.WriteAsync })
    .AllowAnonymous();
app.MapReadiness();
app.MapAuthEndpoints();
app.MapProductEndpoints();
app.MapStockEndpoints();
app.MapSalesOrderEndpoints();
app.MapReplenishmentEndpoints();
app.MapPurchaseSuggestionEndpoints();
app.MapReportEndpoints();
app.MapJobsDashboard();

await app.RunAsync();
