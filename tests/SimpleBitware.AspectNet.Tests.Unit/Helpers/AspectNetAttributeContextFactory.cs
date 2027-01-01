using SimpleBitware.AspectNet.Abstractions.Attributes;

namespace SimpleBitware.AspectNet.Tests.Unit.Helpers;

internal static class AspectNetAttributeContextFactory
{
    public static AspectNetAttributeContext CreateContext<T>() => new()
    {
        ClassType = typeof(T),
        MemberName = "Method"
    };
}
