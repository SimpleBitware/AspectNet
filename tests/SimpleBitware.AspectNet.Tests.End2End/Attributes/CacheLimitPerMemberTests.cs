using SimpleBitware.AspectNet.Tests.Library.TestClasses;

namespace SimpleBitware.AspectNet.Tests.End2End.Attributes;

[TestFixture]
public class CacheLimitPerMemberTests
{
    [Test]
    public void Should_Have_Separate_Cache_Limits_Per_Member()
    {
        //given
        var testClass = new CacheLimitPerMemberTestClass();

        // 1. Fill cache for MethodA with parameter 1
        testClass.MethodA(1); // Executed. Cache: {1}
        Assert.That(testClass.MethodAExecutionCount, Is.EqualTo(1));

        // 2. Fill cache for MethodB with parameter 1
        // If the cache was shared by parameters only, this might overwrite MethodA's entry if they used the same cache.
        // If the cache was shared by limits (SizeLimit=1), this might evict MethodA's entry if they shared the same BoundedCache.
        testClass.MethodB(1); // Executed. Cache B: {1}
        Assert.That(testClass.MethodBExecutionCount, Is.EqualTo(1));

        // 3. Call MethodA(1) again. It should be a cache HIT if MethodA has its own cache.
        testClass.MethodA(1); // HIT
        Assert.That(testClass.MethodAExecutionCount, Is.EqualTo(1), "MethodA should have its own cache and not be evicted by MethodB");

        // 4. Call MethodA(2). This should evict MethodA(1) because SizeLimit = 1.
        testClass.MethodA(2); // Executed. Cache A: {2}
        Assert.That(testClass.MethodAExecutionCount, Is.EqualTo(2));

        // 5. Call MethodA(1) again. This should be a MISS.
        testClass.MethodA(1); // Executed. Cache A: {1}
        Assert.That(testClass.MethodAExecutionCount, Is.EqualTo(3));

        // 6. Call MethodB(1) again. It should still be a HIT if MethodB has its own cache.
        testClass.MethodB(1); // HIT
        Assert.That(testClass.MethodBExecutionCount, Is.EqualTo(1), "MethodB should have its own cache and not be evicted by MethodA");

        // 7. Verify cross-class isolation
        var anotherTestClass = new AnotherCacheLimitPerMemberTestClass();
        anotherTestClass.MethodA(1); // Executed.
        Assert.That(anotherTestClass.MethodAExecutionCount, Is.EqualTo(1));
        
        testClass.MethodA(1); // Should still be a HIT from previous step 5.
        Assert.That(testClass.MethodAExecutionCount, Is.EqualTo(3), "testClass.MethodA should not be affected by anotherTestClass.MethodA");
    }
}
