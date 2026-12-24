using SimpleBitware.AspectNet.Attributes;

namespace SimpleBitware.AspectNet.Tests.Library.TestClasses;

public sealed class AnotherCacheLimitPerMemberTestClass
{
    private int methodAExecutionCount;

    public int MethodAExecutionCount => Volatile.Read(ref methodAExecutionCount);

    [Cache(SizeLimit = 1)]
    public int MethodA(int value) => value + Interlocked.Increment(ref methodAExecutionCount);
}
