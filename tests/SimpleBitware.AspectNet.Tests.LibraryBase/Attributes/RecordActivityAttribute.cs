using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Tests.LibraryBase.Extensions;

namespace SimpleBitware.AspectNet.Tests.LibraryBase.Attributes;

[AttributeUsage( AttributeTargets.Class | AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Constructor, AllowMultiple = true)]
public class RecordActivityAttribute : AbstractAspectNetAttribute
{
    public bool SkipExecution { get; set; }

    public override void OnEntry(AspectNetAttributeContext context)
    {
        if (SkipExecution)
            context.SkipMethodExecution = true;
        
        Record(context, nameof(OnEntry));
    }

    public override void OnSuccess(AspectNetAttributeContext context) => Record(context, nameof(OnSuccess));

    public override void OnException(AspectNetAttributeContext context) => Record(context, nameof(OnException));

    public override void OnExit(AspectNetAttributeContext context) => Record(context, nameof(OnExit));

    private void Record(AspectNetAttributeContext context, string aspectMethodName)
    {
        var key = context.GetActivityKey();
        var activities = ActivitiesStorage.Activities.GetOrAdd(key, static _ => []);
        var activity = new Activity
        {
            Context = context.PartialDeepCopy(),
            AspectMethodName = aspectMethodName,
            Aspect = this
        };

        lock (activities)
            activities.Add(activity);
    }
}
