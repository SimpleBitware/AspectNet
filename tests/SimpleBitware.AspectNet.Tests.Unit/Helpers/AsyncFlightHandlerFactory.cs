using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Aspects.SingleFlight.Runtime;
using SimpleBitware.AspectNet.Tests.Unit.Extensions;

namespace SimpleBitware.AspectNet.Tests.Unit.Helpers;

internal static class AsyncFlightHandlerFactory
{
    public static AsyncFlightHandler Create(
        AspectNetAttributeContext aspectNetAttributeContext, 
        Type? resultType, 
        CancellationToken cancellationToken = default, 
        string? cancellationTokenParameterName = null)
        => new(aspectNetAttributeContext.GetUniqueMethodExecutionReference(), resultType, cancellationToken, cancellationTokenParameterName);
}
