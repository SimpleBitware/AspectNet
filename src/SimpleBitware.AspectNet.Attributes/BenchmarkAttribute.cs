using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SimpleBitware.AspectNet.Abstractions.Attributes;

namespace SimpleBitware.AspectNet.Attributes;

/// <summary>
/// Measures the execution time of a class, method, property, or constructor and writes it to the configured logger.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Constructor)]
public class BenchmarkAttribute: AbstractAspectNetAttribute
{
    private const string StopwatchDataKey = nameof(BenchmarkAttribute);
    private readonly ILogger<BenchmarkAttribute> logger;

    /// <summary>
    /// Gets or sets the <see cref="TimeSpan"/> format used for the benchmark log value.
    /// </summary>
    /// <remarks>
    /// Defaults to <c>dd\:hh\:mm\:ss\.ffffff</c>.
    /// </remarks>
    public string Format { get; set; } = @"dd\:hh\:mm\:ss\.ffffff";

    /// <summary>
    /// Initializes a benchmark aspect and resolves the logging service.
    /// </summary>
    /// <exception cref="ArgumentNullException">
    /// Thrown when AspectNet has no service provider configured.
    /// Application's IoC needs to be registered using <see cref="SimpleBitware.AspectNet.Abstractions.Extensions.DependencyInjection.ServiceProviderExtensions.UseAspectNet"/>.
    /// </exception>
    public BenchmarkAttribute()
    {
        logger = ServiceProvider?.GetRequiredService<ILogger<BenchmarkAttribute>>() ?? throw new ArgumentNullException(nameof(ServiceProvider));
    }

    /// <inheritdoc />
    public override void OnEntry(AspectNetAttributeContext context)
    {
        var stopwatch = new Stopwatch();
        context.Data[StopwatchDataKey] = stopwatch;
        stopwatch.Start();
        base.OnEntry(context);
    }

    /// <inheritdoc />
    public override void OnExit(AspectNetAttributeContext context)
    {
        base.OnExit(context);
        GetStopwatch(context)?.Stop();
        LogBenchmark(context);
    }

    private void LogBenchmark(AspectNetAttributeContext context)
    {
        logger.LogInformation("{0}.{1} run for {2}", context.ClassType.FullName, context.MemberName, GetStopwatch(context)?.Elapsed.ToString(Format, CultureInfo.InvariantCulture) ?? "error");
    }

    private static Stopwatch? GetStopwatch(AspectNetAttributeContext context)
        => context.Data.TryGetValue(StopwatchDataKey, out var stopwatch) ? stopwatch as Stopwatch : null;
}
