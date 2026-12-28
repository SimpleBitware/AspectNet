using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Tests.Unit.Attributes.Benchmark;

namespace SimpleBitware.AspectNet.Tests.Unit.Helpers;

internal static class AspectNetAttributeContextFactory
{
    public static AspectNetAttributeContext CreateContext(IServiceProvider serviceProvider) => new()
    {
        ClassType = typeof(BenchmarkAttributeTests),
        MemberName = "Method",
        ServiceProvider = serviceProvider
    };
}
