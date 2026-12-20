using SimpleBitware.AspectNet.Abstractions.Attributes;

namespace SimpleBitware.AspectNet.Tests.Unit.Abstractions.Runtime;

internal static class AspectNetAttributeContextFactory
{
    public static AspectNetAttributeContext CreateContext()
    {
        return new AspectNetAttributeContext
        {
            ClassType = typeof(AsyncAspectRunnerTests),
            MemberName = nameof(AsyncAspectRunnerTests)
        };
    }
}
