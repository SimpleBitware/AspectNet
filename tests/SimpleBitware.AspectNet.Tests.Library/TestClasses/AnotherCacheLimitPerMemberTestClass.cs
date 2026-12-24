using SimpleBitware.AspectNet.Attributes;

namespace SimpleBitware.AspectNet.Tests.Library.TestClasses;

public sealed class AnotherCacheLimitPerMemberTestClass
{
    private int methodAInstanceExecutionCount;

    public int MethodAInstanceExecutionCount => Volatile.Read(ref methodAInstanceExecutionCount);

    [Cache(SizeLimit = 1)]
    public int MethodAInstanceCache(int value) => value + Interlocked.Increment(ref methodAInstanceExecutionCount);
}
