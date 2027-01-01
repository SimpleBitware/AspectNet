using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using SimpleBitware.AspectNet.Abstractions.Attributes;

namespace SimpleBitware.AspectNet.Aspects.Logging.Helpers;

internal static class AspectLogFormatter
{
    private const string OriginalFormatKey = "{OriginalFormat}";
    private static readonly Regex PlaceholderRegex = new(@"\{(?<name>[^{}:]+)(?::(?<format>[^{}]+))?\}",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static void LogAspect(AspectNetAttributeContext context, string format, LogLevel level, Exception? exception)
        => Log(context, format, nameof(LogAttribute), level, exception);

    private static void Log(AspectNetAttributeContext context, string format, string aspectName, LogLevel level, Exception? exception)
    {
        var loggerType = typeof(ILogger<>).MakeGenericType(context.ClassType);
        var logger = context.ServiceProvider?.GetService(loggerType) as ILogger
            ?? throw new InvalidOperationException($"{aspectName} requires an {loggerType} service.");
        var message = new StringBuilder();
        var template = new StringBuilder();
        var properties = new List<KeyValuePair<string, object?>>();
        var position = 0;

        foreach (Match match in PlaceholderRegex.Matches(format))
        {
            var name = match.Groups["name"].Value;
            var isBuiltIn = name is "classFullName" or "className" or "memberName";
            if (match.Groups["format"].Success ||
                (!isBuiltIn && !context.Parameters.Keys.Contains(name, StringComparer.Ordinal)))
                continue;

            var literal = format.Substring(position, match.Index - position);
            message.Append(literal);
            AppendTemplateLiteral(template, literal);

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
                default:
                    value = context.Parameters[name].ParameterValue;
                    rendered = value is null ? "null" : Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
                    break;
            }

            template.Append('{').Append(name).Append('}');
            properties.Add(new KeyValuePair<string, object?>(name, value));
            message.Append(rendered);
            position = match.Index + match.Length;
        }

        var remaining = format.Substring(position);
        message.Append(remaining);
        AppendTemplateLiteral(template, remaining);
        properties.Add(new KeyValuePair<string, object?>(OriginalFormatKey, template.ToString()));

        var formattedMessage = message.ToString();
        logger.Log(level, default, properties, exception, (_, _) => formattedMessage);
    }

    private static void AppendTemplateLiteral(StringBuilder template, string literal)
        => template.Append(literal.Replace("{", "{{").Replace("}", "}}"));
}
