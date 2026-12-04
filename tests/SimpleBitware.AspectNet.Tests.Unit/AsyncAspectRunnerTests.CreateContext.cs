using SimpleBitware.AspectNet.Abstractions.Attributes;

namespace SimpleBitware.AspectNet.Tests.Unit;

public partial class AsyncAspectRunnerTests
{
    private static AspectNetAttributeContext CreateContext()
    {
        return new AspectNetAttributeContext
        {
            ClassType = typeof(AsyncAspectRunnerTests),
            MemberName = nameof(AsyncAspectRunnerTests)
        };
    }
}
