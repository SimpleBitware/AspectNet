using System.Diagnostics;
using Microsoft.Extensions.Logging;
using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Aspects.Benchmark.Helpers;

namespace SimpleBitware.AspectNet.Aspects;

/// <summary>
/// Measures execution time and writes it to the configured logger.
/// </summary>
/// <remarks>
/// Can be applied to a class, method, property, or constructor. AspectNet must be configured with a service
/// provider that supplies an <see cref="ILogger{TCategoryName}"/> for the decorated class.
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
    private const string DefaultLogFormat = "{classFullName}.{memberName} run for {runTime}";
    /// <summary>
    /// Gets or sets the default benchmark log pattern.
    /// </summary>
    /// <value>Defaults to <c>{classFullName}.{memberName} run for {runTime}</c>.</value>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    public static string DefaultFormat
    {
        get => field;
        set => field = value ?? throw new ArgumentNullException(nameof(value));
    } = DefaultLogFormat;

    /// <summary>
    /// Gets or sets the log format for this attribute, overriding <see cref="DefaultFormat"/>.
    /// </summary>
    /// <remarks>
    /// Supported placeholders are <c>{classFullName}</c>, <c>{className}</c>, <c>{memberName}</c>,
    /// <c>{runTime}</c>, <c>{runTime:format}</c>, and parameter names such as <c>{id}</c>. Without an inline format,
    /// the runtime uses <c>dd\:hh\:mm\:ss\.ffffff</c>. Colons and periods in an inline format
    /// are treated as literals unless already escaped or quoted. A parameter placeholder renders only its value,
    /// with null values written as <c>null</c>; for example, <c>id={id}</c> renders as <c>id=3</c>.
    /// Parameter names are case-sensitive;
    /// unknown placeholders are left unchanged. Built-in placeholders take precedence over parameter names.
    /// Structured log properties contain the selected parameter values and the runtime as a <see cref="TimeSpan"/>.
    /// Including parameters may expose sensitive values.
    /// </remarks>
    /// <value>Defaults to <see langword="null"/>, which uses <see cref="DefaultFormat"/>.</value>
    public string? Format { get; set; }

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
        AspectLogFormatter.LogBenchmark(context, Format ?? DefaultFormat, GetStopwatch(context)?.Elapsed);
    }

    private static Stopwatch? GetStopwatch(AspectNetAttributeContext context)
        => context.Data.TryGetValue(StopwatchDataKey, out var stopwatch) ? stopwatch as Stopwatch : null;
}
