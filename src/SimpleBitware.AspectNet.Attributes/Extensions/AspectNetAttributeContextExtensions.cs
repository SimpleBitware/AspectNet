using SimpleBitware.AspectNet.Abstractions.Attributes;

namespace SimpleBitware.AspectNet.Attributes.Extensions;

internal static class AspectNetAttributeContextExtensions
{
    extension(AspectNetAttributeContext aspectNetAttributeContext)
    {
        public CancellationToken GetCancellationToken(out string? paramName)
        {
            var match = aspectNetAttributeContext.Parameters
                .FirstOrDefault(p => p.Value is CancellationToken);

            if (match.Value is CancellationToken ct)
            {
                paramName = match.Key;
                return ct;
            }

            paramName = null;
            return CancellationToken.None;
        }

        public string BuildFlightKey()
        {
            var args = string.Join("|", aspectNetAttributeContext.Parameters.Select(p =>
            {
                return p.Value switch
                {
                    null => $"{p.Key}=<null>",
                    CancellationToken => $"{p.Key}=<ct>",
                    _ => $"{p.Key}={p.Value}"
                };
            }));

            return $"{aspectNetAttributeContext.ClassType.FullName}.{aspectNetAttributeContext.MemberName}({args})";
        }
    }
}
