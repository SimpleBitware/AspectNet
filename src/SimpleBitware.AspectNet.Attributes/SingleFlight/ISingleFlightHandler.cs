using SimpleBitware.AspectNet.Abstractions.Attributes;

namespace SimpleBitware.AspectNet.Attributes.SingleFlight;

internal interface ISingleFlightHandler
{
    void OnEntry(AspectNetAttributeContext context);
    void OnSuccess(AspectNetAttributeContext context);
    void OnException(AspectNetAttributeContext context);
    void OnExit(AspectNetAttributeContext context);
}
