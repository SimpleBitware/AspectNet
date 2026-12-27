using SimpleBitware.AspectNet.Abstractions.Attributes;

namespace SimpleBitware.AspectNet.Tests.Unit.Abstractions.Runtime;

internal sealed class RecordingAspect : IAspectNetAttribute
{
    public int Priority { get; set; } = int.MaxValue;
    public List<string> Calls { get; } = [];
    public Action<IAspectNetAttribute, AspectNetAttributeContext>? EntryHandler { get; init; }
    public Action<IAspectNetAttribute, AspectNetAttributeContext>? SuccessHandler { get; init; }
    public Action<IAspectNetAttribute, AspectNetAttributeContext>? ExceptionHandler { get; init; }
    public Action<IAspectNetAttribute, AspectNetAttributeContext>? ExitHandler { get; init; }

    public void OnEntry(AspectNetAttributeContext context)
    {
        Calls.Add(nameof(OnEntry));
        EntryHandler?.Invoke(this, context);
    }

    public void OnSuccess(AspectNetAttributeContext context)
    {
        Calls.Add(nameof(OnSuccess));
        SuccessHandler?.Invoke(this, context);
    }

    public void OnExit(AspectNetAttributeContext context)
    {
        Calls.Add(nameof(OnExit));
        ExitHandler?.Invoke(this, context);
    }

    public void OnException(AspectNetAttributeContext context)
    {
        Calls.Add(nameof(OnException));
        ExceptionHandler?.Invoke(this, context);
    }
}
