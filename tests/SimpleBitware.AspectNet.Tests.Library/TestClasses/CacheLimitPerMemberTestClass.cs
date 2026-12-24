using SimpleBitware.AspectNet.Attributes;

namespace SimpleBitware.AspectNet.Tests.Library.TestClasses;

public sealed class CacheLimitPerMemberTestClass
{
    private int methodAExecutionCount;
    private int methodBExecutionCount;

    public int MethodAExecutionCount => Volatile.Read(ref methodAExecutionCount);
    public int MethodBExecutionCount => Volatile.Read(ref methodBExecutionCount);

    [Cache(SizeLimit = 1)]
    public int MethodA(int value) => value + Interlocked.Increment(ref methodAExecutionCount);

    [Cache(SizeLimit = 1)]
    public int MethodB(int value) => value + Interlocked.Increment(ref methodBExecutionCount);
}
