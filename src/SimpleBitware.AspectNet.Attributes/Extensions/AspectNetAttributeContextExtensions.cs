using SimpleBitware.AspectNet.Abstractions.Attributes;

namespace SimpleBitware.AspectNet.Attributes.Extensions;

internal static class AspectNetAttributeContextExtensions
{
    extension(AspectNetAttributeContext aspectNetAttributeContext)
    {
        public CancellationToken GetCancellationToken(out string? paramName)
        {
            foreach (var parameter in aspectNetAttributeContext.Parameters)
            {
                if (parameter.Value is not CancellationToken ct) 
                    continue;
            
                paramName = parameter.Key;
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
