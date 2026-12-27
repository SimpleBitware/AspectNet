using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.Logging;
using SimpleBitware.AspectNet.Abstractions.Attributes;

namespace SimpleBitware.AspectNet.Attributes;

/// <summary>
/// Measures execution time and writes it to the configured logger.
/// </summary>
/// <remarks>
/// Can be applied to a class, method, property, or constructor. AspectNet must be configured with a service
/// provider that supplies <see cref="ILogger{TCategoryName}"/> for this attribute.
/// </remarks>
/// <example>
/// <code>
/// [Benchmark]
/// public string GetValue() => "value";
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Constructor)]
public class BenchmarkAttribute : AbstractAspectNetAttribute
{
    private const string StopwatchDataKey = "Stopwatch";

    /// <summary>
    /// Gets or sets the <see cref="TimeSpan"/> format used for the benchmark log value.
    /// </summary>
    /// <value>Defaults to <c>dd\:hh\:mm\:ss\.ffffff</c>.</value>
    public string Format { get; set; } = @"dd\:hh\:mm\:ss\.ffffff";

    /// <summary>
    /// Starts measuring the invocation duration.
    /// </summary>
    /// <param name="context">The context used to store the stopwatch.</param>
    public override void OnEntry(AspectNetAttributeContext context)
    {
        var stopwatch = new Stopwatch();
        context.Data[StopwatchDataKey] = stopwatch;
        stopwatch.Start();
        base.OnEntry(context);
    }

    /// <summary>
    /// Stops measuring and logs the invocation duration.
    /// </summary>
    /// <param name="context">The context containing the stopwatch and member information.</param>
    public override void OnExit(AspectNetAttributeContext context)
    {
        base.OnExit(context);
        GetStopwatch(context)?.Stop();
        LogBenchmark(context);
    }

    private void LogBenchmark(AspectNetAttributeContext context)
    {
        var logger = context.GetCachedService<ILogger<BenchmarkAttribute>>();
        logger.LogInformation("{0}.{1} run for {2}", context.ClassType.FullName, context.MemberName, GetStopwatch(context)?.Elapsed.ToString(Format, CultureInfo.InvariantCulture) ?? "error");
    }

    private static Stopwatch? GetStopwatch(AspectNetAttributeContext context)
        => context.Data.TryGetValue(StopwatchDataKey, out var stopwatch) ? stopwatch as Stopwatch : null;
}
