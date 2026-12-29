using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Aspects.Cache;

namespace SimpleBitware.AspectNet.Aspects.SingleFlight.Extensions;

internal static class AspectNetAttributeContextExtensions
{
    extension(AspectNetAttributeContext context)
    {
        public CancellationToken GetCancellationToken(out string? paramName)
        {
            paramName = null;
            if (context?.Parameters is null || context.Parameters.Count == 0)
                return CancellationToken.None;

            foreach (var entry in context.Parameters)
            {
                var info = entry.Value;
                if (info is null)
                    continue;

                var isCancellationToken = info.Type == typeof(CancellationToken) || info.ParameterValue is CancellationToken;
                if (!isCancellationToken)
                    continue;

                paramName = entry.Key;
                return info.ParameterValue is CancellationToken token ? token : CancellationToken.None;
            }

            return CancellationToken.None;
        }

        public MemberExecutionReference GetUniqueMethodExecutionReference()
            => MemberExecutionReference.Create(
                context.ClassType,
                context.MemberName,
                context.ReturnType,
                null,
                context.Parameters);
    }
}
