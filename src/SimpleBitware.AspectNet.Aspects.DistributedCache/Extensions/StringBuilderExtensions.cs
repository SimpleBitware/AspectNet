using System.Globalization;
using System.Text;

namespace SimpleBitware.AspectNet.Aspects.DistributedCache.Extensions;

internal static class StringBuilderExtensions
{
    extension(StringBuilder builder)
    {
        public StringBuilder AppendKeyPart(string? value)
        {
            value ??= string.Empty;
            builder.Append(value.Length.ToString(CultureInfo.InvariantCulture))
                .Append(':')
                .Append(value);

            return builder;
        }   
    }
}
