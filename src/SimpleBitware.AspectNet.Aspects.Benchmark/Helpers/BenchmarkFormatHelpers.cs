using System.Text;

namespace SimpleBitware.AspectNet.Aspects.Benchmark.Helpers;

internal static class BenchmarkFormatHelpers
{
    internal static void AppendTemplateLiteral(StringBuilder template, string literal)
        => template.Append(literal.Replace("{", "{{").Replace("}", "}}"));

    internal static string NormalizeTimeFormat(string format)
    {
        if (format.Length == 1 && "dhmsfF".IndexOf(format[0]) >= 0)
            return "%" + format;

        var result = new StringBuilder(format.Length);
        char quote = '\0';
        for (var index = 0; index < format.Length; index++)
        {
            var character = format[index];
            if (character == '\\' && index + 1 < format.Length)
            {
                result.Append(character).Append(format[++index]);
                continue;
            }

            if (character == '\'' || character == '"')
            {
                if (quote == '\0')
                    quote = character;
                else if (quote == character)
                    quote = '\0';
            }
            else if (quote == '\0' && (character == ':' || character == '.'))
                result.Append('\\');

            result.Append(character);
        }

        return result.ToString();
    }
}
