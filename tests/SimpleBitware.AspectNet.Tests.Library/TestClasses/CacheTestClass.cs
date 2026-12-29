using SimpleBitware.AspectNet.Attributes;

namespace SimpleBitware.AspectNet.Tests.Library.TestClasses;

public sealed class CacheTestClass
{
    private int methodExecutionCount;
    private int asyncMethodExecutionCount;

    public int MethodExecutionCount => Volatile.Read(ref methodExecutionCount);
    public int AsyncMethodExecutionCount => Volatile.Read(ref asyncMethodExecutionCount);

    [Cache]
    public int Execute(int value) => value + Interlocked.Increment(ref methodExecutionCount);

    [Cache]
    public async Task<int> ExecuteAsync(int value)
    {
        var executionCount = Interlocked.Increment(ref asyncMethodExecutionCount);
        await Task.Yield();
        return value + executionCount;
    }
}
