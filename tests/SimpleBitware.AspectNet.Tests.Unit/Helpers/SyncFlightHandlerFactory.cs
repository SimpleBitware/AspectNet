using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Aspects.SingleFlight.Runtime;
using SimpleBitware.AspectNet.Tests.Unit.Extensions;

namespace SimpleBitware.AspectNet.Tests.Unit.Helpers;

internal static class SyncFlightHandlerFactory
{
    public static SyncFlightHandler Create(AspectNetAttributeContext aspectNetAttributeContext, CancellationToken cancellationToken = default)
        => new(aspectNetAttributeContext.GetUniqueMethodExecutionReference(), cancellationToken);
}
