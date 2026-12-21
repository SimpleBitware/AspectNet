using SimpleBitware.AspectNet.Attributes;

namespace SimpleBitware.AspectNet.Tests.Library.TestClasses;

public sealed class CacheTestClass
{
    private int syncMethodExecutionCount;
    private int syncPropertyExecutionCount;
    private int asyncMethodExecutionCount;
    private int asyncPropertyExecutionCount;
    private int expiringMethodExecutionCount;
    private int sizeLimitedMethodExecutionCount;
    private int asyncExpiringMethodExecutionCount;
    private int asyncSizeLimitedMethodExecutionCount;

    public int SyncMethodExecutionCount => Volatile.Read(ref syncMethodExecutionCount);
    public int SyncPropertyExecutionCount => Volatile.Read(ref syncPropertyExecutionCount);
    public int AsyncMethodExecutionCount => Volatile.Read(ref asyncMethodExecutionCount);
    public int AsyncPropertyExecutionCount => Volatile.Read(ref asyncPropertyExecutionCount);
    public int ExpiringMethodExecutionCount => Volatile.Read(ref expiringMethodExecutionCount);
    public int SizeLimitedMethodExecutionCount => Volatile.Read(ref sizeLimitedMethodExecutionCount);
    public int AsyncExpiringMethodExecutionCount => Volatile.Read(ref asyncExpiringMethodExecutionCount);
    public int AsyncSizeLimitedMethodExecutionCount => Volatile.Read(ref asyncSizeLimitedMethodExecutionCount);

    [Cache]
    public int Execute(int value) => value + Interlocked.Increment(ref syncMethodExecutionCount);

    [Cache]
    public int CachedProperty => Interlocked.Increment(ref syncPropertyExecutionCount);

    [Cache(Duration = "00:00:00.250")]
    public int ExecuteWithExpiration() => Interlocked.Increment(ref expiringMethodExecutionCount);

    [Cache(SizeLimit = 1)]
    public int ExecuteWithSizeLimit(int value) => value + Interlocked.Increment(ref sizeLimitedMethodExecutionCount);

    [Cache(Duration = "00:00:00.250")]
    public async Task<int> ExecuteAsyncWithExpiration()
    {
        await Task.Yield();
        return Interlocked.Increment(ref asyncExpiringMethodExecutionCount);
    }

    [Cache(SizeLimit = 1)]
    public async Task<int> ExecuteAsyncWithSizeLimit(int value)
    {
        var executionCount = Interlocked.Increment(ref asyncSizeLimitedMethodExecutionCount);
        await Task.Yield();
        return value + executionCount;
    }

    [Cache]
    public async Task<int> ExecuteAsync(int value)
    {
        var executionCount = Interlocked.Increment(ref asyncMethodExecutionCount);
        await Task.Yield();
        return value + executionCount;
    }

    [Cache]
    public Task<int> CachedAsyncProperty => ExecuteAsyncProperty();

    private async Task<int> ExecuteAsyncProperty()
    {
        var executionCount = Interlocked.Increment(ref asyncPropertyExecutionCount);
        await Task.Yield();
        return executionCount;
    }
}
