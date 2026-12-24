using SimpleBitware.AspectNet.Attributes;
using SimpleBitware.AspectNet.Attributes.Cache;

namespace SimpleBitware.AspectNet.Tests.Library.TestClasses;

public sealed class CacheLimitPerMemberTestClass
{
    private int methodAInstanceExecutionCount;
    private int methodBInstanceExecutionCount;
    private int methodASharedExecutionCount;
    private int methodBSharedExecutionCount;

    public int MethodAInstanceExecutionCount => Volatile.Read(ref methodAInstanceExecutionCount);
    public int MethodBInstanceExecutionCount => Volatile.Read(ref methodBInstanceExecutionCount);
    public int MethodASharedExecutionCount => Volatile.Read(ref methodASharedExecutionCount);
    public int MethodBSharedExecutionCount => Volatile.Read(ref methodBSharedExecutionCount);

    [Cache(SizeLimit = 1, CachePolicy = CachePolicy.PerInstance)]
    public int MethodAInstanceCache(int value) => value + Interlocked.Increment(ref methodAInstanceExecutionCount);

    [Cache(SizeLimit = 1, CachePolicy = CachePolicy.PerInstance)]
    public int MethodBInstanceCache(int value) => value + Interlocked.Increment(ref methodBInstanceExecutionCount);
    
    [Cache(SizeLimit = 1, CachePolicy = CachePolicy.PerClass)]
    public int MethodASharedCache(int value) => value + Interlocked.Increment(ref methodASharedExecutionCount);

    [Cache(SizeLimit = 1)]
    public int MethodBSharedCache(int value) => value + Interlocked.Increment(ref methodBSharedExecutionCount);
}
