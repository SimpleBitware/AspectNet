using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Attributes.Benchmark;

namespace SimpleBitware.AspectNet.Attributes.Helpers;

internal static class AspectLogFormatter
{
    private const string DefaultTimeFormat = @"dd\:hh\:mm\:ss\.ffffff";
    private const string OriginalFormatKey = "{OriginalFormat}";
    private static readonly Regex PlaceholderRegex = new(@"\{(?<name>[^{}:]+)(?::(?<format>[^{}]+))?\}",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    internal static void LogBenchmark(AspectNetAttributeContext context, string format, TimeSpan? elapsed)
    {
        Log(context, format, nameof(BenchmarkAttribute), LogLevel.Information, null, match =>
        {
            if (match.Groups["name"].Value != "runTime")
                return null;

            var inlineFormat = match.Groups["format"];
            var timeFormat = inlineFormat.Success
                ? BenchmarkFormatHelpers.NormalizeTimeFormat(inlineFormat.Value)
                : DefaultTimeFormat;
            object value = elapsed.HasValue ? elapsed.Value : "error";
            var rendered = elapsed?.ToString(timeFormat, CultureInfo.InvariantCulture) ?? "error";
            return (value, rendered, $"{{runTime:{timeFormat}}}");
        });
    }

    internal static void LogAspect(AspectNetAttributeContext context, string format, LogLevel level, Exception? exception)
        => Log(context, format, nameof(LogAttribute), level, exception, null);

    private static void Log(AspectNetAttributeContext context, string format, string aspectName,
        LogLevel level, Exception? exception,
        Func<Match, (object? Value, string Rendered, string Template)?>? formatSpecialPlaceholder)
    {
        var loggerType = typeof(ILogger<>).MakeGenericType(context.ClassType);
        var logger = context.GetCachedService(loggerType) as ILogger
            ?? throw new InvalidOperationException($"{aspectName} requires an {loggerType} service.");
        var message = new StringBuilder();
        var template = new StringBuilder();
        var properties = new List<KeyValuePair<string, object?>>();
        var position = 0;

        foreach (Match match in PlaceholderRegex.Matches(format))
        {
            var name = match.Groups["name"].Value;
            var special = formatSpecialPlaceholder?.Invoke(match);
            var isBuiltIn = name is "classFullName" or "className" or "memberName";
            if (!special.HasValue && (match.Groups["format"].Success ||
                (!isBuiltIn && !context.Parameters.Keys.Contains(name, StringComparer.Ordinal))))
                continue;

            var literal = format.Substring(position, match.Index - position);
            message.Append(literal);
            BenchmarkFormatHelpers.AppendTemplateLiteral(template, literal);

            object? value;
            string rendered;
            if (special is { } formatted)
            {
                value = formatted.Value;
                rendered = formatted.Rendered;
                template.Append(formatted.Template);
            }
            else
            {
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
                    default:
                        value = context.Parameters[name].ParameterValue;
                        rendered = $"{name}={(value is null ? "null" : Convert.ToString(value, CultureInfo.InvariantCulture))}";
                        template.Append(name).Append('=');
                        break;
                }

                template.Append('{').Append(name).Append('}');
            }
            properties.Add(new KeyValuePair<string, object?>(name, value));
            message.Append(rendered);
            position = match.Index + match.Length;
        }

        var remaining = format.Substring(position);
        message.Append(remaining);
        BenchmarkFormatHelpers.AppendTemplateLiteral(template, remaining);
        properties.Add(new KeyValuePair<string, object?>(OriginalFormatKey, template.ToString()));

        var formattedMessage = message.ToString();
        logger.Log(level, default, properties, exception, (_, _) => formattedMessage);
    }
}
