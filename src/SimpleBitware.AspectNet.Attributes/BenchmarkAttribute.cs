using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Attributes.Benchmark;

namespace SimpleBitware.AspectNet.Attributes;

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
    private const string DefaultTimeFormat = @"dd\:hh\:mm\:ss\.ffffff";
    private const string OriginalFormatKey = "{OriginalFormat}";

    private static readonly Regex PlaceholderRegex = new(@"\{(?<name>[^{}:]+)(?::(?<timeFormat>[^{}]+))?\}",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>
    /// Gets or sets the application-wide benchmark log pattern.
    /// </summary>
    /// <value>Defaults to <c>{classFullName}.{memberName} run for {runTime}</c>.</value>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    public static string GlobalFormat
    {
        get => field;
        set => field = value ?? throw new ArgumentNullException(nameof(value));
    } = DefaultLogFormat;

    /// <summary>
    /// Gets or sets the log format for this attribute, overriding <see cref="GlobalFormat"/>.
    /// </summary>
    /// <remarks>
    /// Supported placeholders are <c>{classFullName}</c>, <c>{className}</c>, <c>{memberName}</c>,
    /// <c>{runTime}</c>, <c>{runTime:format}</c>, and parameter names such as <c>{id}</c>. Without an inline format,
    /// the runtime uses <c>dd\:hh\:mm\:ss\.ffffff</c>. Colons and periods in an inline format
    /// are treated as literals unless already escaped or quoted. A parameter placeholder is rendered as
    /// <c>name=value</c>, with null values written as <c>null</c>. Parameter names are case-sensitive;
    /// unknown placeholders are left unchanged. Built-in placeholders take precedence over parameter names.
    /// Structured log properties contain the selected parameter values and the runtime as a <see cref="TimeSpan"/>.
    /// Including parameters may expose sensitive values.
    /// </remarks>
    /// <value>Defaults to <see langword="null"/>, which uses <see cref="GlobalFormat"/>.</value>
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
        var loggerType = typeof(ILogger<>).MakeGenericType(context.ClassType);
        var logger = context.GetCachedService(loggerType) as ILogger
            ?? throw new InvalidOperationException($"BenchmarkAttribute requires an {loggerType} service.");
        var format = Format ?? GlobalFormat;
        var message = new StringBuilder();
        var template = new StringBuilder();
        var properties = new List<KeyValuePair<string, object?>>();
        var position = 0;

        foreach (Match match in PlaceholderRegex.Matches(format))
        {
            var name = match.Groups["name"].Value;
            var hasTimeFormat = match.Groups["timeFormat"].Success;
            var isBuiltIn = name is "classFullName" or "className" or "memberName" or "runTime";
            if ((hasTimeFormat && name != "runTime") ||
                (!isBuiltIn && !context.Parameters.Keys.Contains(name, StringComparer.Ordinal)))
                continue;

            var literal = format.Substring(position, match.Index - position);
            message.Append(literal);
            BenchmarkFormatHelpers.AppendTemplateLiteral(template, literal);

            object? value;
            string rendered;
            switch (name)
            {
                case "classFullName":
                    rendered = context.ClassType.FullName ?? context.ClassType.Name;
                    value = rendered;
                    break;
                case "className":
                    rendered = context.ClassType.Name;
                    value = rendered;
                    break;
                case "memberName":
                    rendered = context.MemberName;
                    value = rendered;
                    break;
                case "runTime":
                    var timeFormat = hasTimeFormat
                        ? BenchmarkFormatHelpers.NormalizeTimeFormat(match.Groups["timeFormat"].Value)
                        : DefaultTimeFormat;
                    var elapsed = GetStopwatch(context)?.Elapsed;
                    value = elapsed.HasValue ? elapsed.Value : "error";
                    rendered = elapsed?.ToString(timeFormat, CultureInfo.InvariantCulture) ?? "error";
                    template.Append("{runTime:").Append(timeFormat).Append('}');
                    break;
                default:
                    value = context.Parameters[name].ParameterValue;
                    rendered = $"{name}={(value is null ? "null" : Convert.ToString(value, CultureInfo.InvariantCulture))}";
                    template.Append(name).Append('=');
                    break;
            }

            if (name != "runTime")
                template.Append('{').Append(name).Append('}');
            properties.Add(new KeyValuePair<string, object?>(name, value));
            message.Append(rendered);
            position = match.Index + match.Length;
        }

        var remaining = format.Substring(position);
        message.Append(remaining);
        BenchmarkFormatHelpers.AppendTemplateLiteral(template, remaining);
        properties.Add(new KeyValuePair<string, object?>(OriginalFormatKey, template.ToString()));

        var formattedMessage = message.ToString();
        logger.Log(LogLevel.Information, default, properties, null, (_, _) => formattedMessage);
    }

    private static Stopwatch? GetStopwatch(AspectNetAttributeContext context)
        => context.Data.TryGetValue(StopwatchDataKey, out var stopwatch) ? stopwatch as Stopwatch : null;
}
