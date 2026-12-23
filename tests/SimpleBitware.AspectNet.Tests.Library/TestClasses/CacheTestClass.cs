using SimpleBitware.AspectNet.Attributes;

namespace SimpleBitware.AspectNet.Tests.Library.TestClasses;

public sealed class CacheTestClass
{
    private int methodExecutionCount;
    private int propertyExecutionCount;
    private int expiringMethodExecutionCount;
    private int sizeLimitedMethodExecutionCount;
    private int memoryLimitedMethodExecutionCount;
    private int memoryLimitExceededMethodExecutionCount;
    
    private int asyncMethodExecutionCount;
    private int asyncPropertyExecutionCount;
    private int asyncExpiringMethodExecutionCount;
    private int asyncSizeLimitedMethodExecutionCount;
    private int asyncMemoryLimitedMethodExecutionCount;
    private int asyncMemoryLimitExceededMethodExecutionCount;

    public int MethodExecutionCount => Volatile.Read(ref methodExecutionCount);
    public int PropertyExecutionCount => Volatile.Read(ref propertyExecutionCount);
    public int ExpiringMethodExecutionCount => Volatile.Read(ref expiringMethodExecutionCount);
    public int SizeLimitedMethodExecutionCount => Volatile.Read(ref sizeLimitedMethodExecutionCount);
    public int MemoryLimitedMethodExecutionCount => Volatile.Read(ref memoryLimitedMethodExecutionCount);
    public int MemoryLimitExceededMethodExecutionCount => Volatile.Read(ref memoryLimitExceededMethodExecutionCount);
    
    public int AsyncMethodExecutionCount => Volatile.Read(ref asyncMethodExecutionCount);
    public int AsyncPropertyExecutionCount => Volatile.Read(ref asyncPropertyExecutionCount);
    public int AsyncExpiringMethodExecutionCount => Volatile.Read(ref asyncExpiringMethodExecutionCount);
    public int AsyncSizeLimitedMethodExecutionCount => Volatile.Read(ref asyncSizeLimitedMethodExecutionCount);
    public int AsyncMemoryLimitedMethodExecutionCount => Volatile.Read(ref asyncMemoryLimitedMethodExecutionCount);
    public int AsyncMemoryLimitExceededMethodExecutionCount => Volatile.Read(ref asyncMemoryLimitExceededMethodExecutionCount);
    
    [Cache(MemoryLimit = 48)]
    public string ExecuteWithMemoryLimit(int value)
    {
        Interlocked.Increment(ref memoryLimitedMethodExecutionCount);
        // On 64-bit: 24-byte aligned string overhead + (length * 2) + null terminator
        // A 10-char string is ~48 bytes (24 + 20 = 44 -> aligned to 48)
        return new string((char)('A' + value), 10);
    }

    [Cache(MemoryLimit = 32)]
    public string ExecuteExceedingMemoryLimit(int value)
    {
        Interlocked.Increment(ref memoryLimitExceededMethodExecutionCount);
        // Larger than 32 bytes
        return new string((char)('A' + value), 100);
    }

    
    [Cache]
    public int Execute(int value) => value + Interlocked.Increment(ref methodExecutionCount);

    [Cache]
    public int CachedProperty => Interlocked.Increment(ref propertyExecutionCount);

    [Cache(Duration = "00:00:00.250")]
    public int ExecuteWithExpiration() => Interlocked.Increment(ref expiringMethodExecutionCount);

    [Cache(SizeLimit = 1)]
    public int ExecuteWithSizeLimit(int value) => value + Interlocked.Increment(ref sizeLimitedMethodExecutionCount);

    [Cache(MemoryLimit = 48)]
    public async Task<string> ExecuteAsyncWithMemoryLimit(int value)
    {
        Interlocked.Increment(ref asyncMemoryLimitedMethodExecutionCount);
        await Task.Yield();
        return new string((char)('A' + value), 10);
    }

    [Cache(MemoryLimit = 32)]
    public async Task<string> ExecuteAsyncExceedingMemoryLimit(int value)
    {
        Interlocked.Increment(ref asyncMemoryLimitExceededMethodExecutionCount);
        await Task.Yield();
        return new string((char)('A' + value), 100);
    }

    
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
