using SimpleBitware.AspectNet.Abstractions.Attributes;

namespace SimpleBitware.AspectNet.Tests.Unit;

public partial class AsyncAspectRunnerTests
{
    private sealed partial class RecordingAspect : IAspectNetAttribute
    {
        public int Priority { get; set; } = int.MaxValue;
        public List<string> Calls { get; } = [];
        public Action<IAspectNetAttribute, AspectNetAttributeContext>? SuccessHandler { get; init; }
        public Action<IAspectNetAttribute, AspectNetAttributeContext>? ExceptionHandler { get; init; }

        public void OnEntry(AspectNetAttributeContext context) => Calls.Add(nameof(OnEntry));

        public void OnSuccess(AspectNetAttributeContext context)
        {
            Calls.Add(nameof(OnSuccess));
            SuccessHandler?.Invoke(this, context);
        }

        public void OnExit(AspectNetAttributeContext context) => Calls.Add(nameof(OnExit));

        public void OnException(AspectNetAttributeContext context)
        {
            Calls.Add(nameof(OnException));
            ExceptionHandler?.Invoke(this, context);
        }
    }
}
