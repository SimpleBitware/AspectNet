using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Attributes.Extensions;
using SimpleBitware.AspectNet.Attributes.SingleFlight;

namespace SimpleBitware.AspectNet.Attributes;

[AttributeUsage(AttributeTargets.Method)]
public sealed class SingleFlightAttribute : AbstractAspectNetAttribute
{
    public override void OnEntry(AspectNetAttributeContext context)
    {
        var returnType = context.ReturnType ?? typeof(void);
        var kind = returnType.ClassifyReturnType();
        var taskResultType = kind == ReturnKind.GenericTask
            ? returnType.GetGenericArguments()[0]
            : null;
        var callerToken = context.GetCancellationToken(out var cancellationTokenParamName);
        var flightKey = context.BuildFlightKey();

        ISingleFlightHandler singleFlightHandler = kind == ReturnKind.Sync
            ? new SyncFlightHandler(flightKey, callerToken)
            : new AsyncFlightHandler(flightKey, taskResultType, callerToken, cancellationTokenParamName);

        // pass the handler reference via Data bag to keep the aspect stateless and thread safe.
        context.Data = singleFlightHandler;
        singleFlightHandler.OnEntry(context);
    }

    public override void OnSuccess(AspectNetAttributeContext context)
        => (context.Data as ISingleFlightHandler)?.OnSuccess(context);

    public override void OnException(AspectNetAttributeContext context)
        => (context.Data as ISingleFlightHandler)?.OnException(context);

    public override void OnExit(AspectNetAttributeContext context)
        => (context.Data as ISingleFlightHandler)?.OnExit(context);
}
