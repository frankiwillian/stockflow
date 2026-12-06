namespace StockFlow.Api.Hosting;

/// <summary>The environments that open with test users and made-up data (ADR 0015).</summary>
internal static class StockFlowEnvironments
{
    /// <summary>The public demonstration in the cloud: real keys and JSON logs, like production, but public users.</summary>
    public const string Demo = "Demo";

    /// <summary>Development or the public demonstration: migrations at startup, the test users and the demonstration data.</summary>
    public static bool HasTestUsers(this IHostEnvironment environment) =>
        environment.IsDevelopment() || environment.IsEnvironment(Demo);
}
