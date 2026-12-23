using SimpleBitware.AspectNet.Tests.Library.TestClasses;

namespace SimpleBitware.AspectNet.Tests.End2End.Attributes;

public partial class CacheAttributeTests
{
    [Test]
    public async Task Should_Cache_Asynchronous_Method_Results_By_Parameter_Value()
    {
        //given
        var cacheTestClass = new CacheTestClass();

        //when
        var firstResult = await cacheTestClass.ExecuteAsync(3);
        var cachedResult = await cacheTestClass.ExecuteAsync(3);
        var differentParameterResult = await cacheTestClass.ExecuteAsync(4);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(firstResult, Is.EqualTo(4));
            Assert.That(cachedResult, Is.EqualTo(4));
            Assert.That(differentParameterResult, Is.EqualTo(6));
            Assert.That(cacheTestClass.AsyncMethodExecutionCount, Is.EqualTo(2));
        }
    }

    [Test]
    public async Task Should_Cache_Asynchronous_Property_Result()
    {
        //given
        var cacheTestClass = new CacheTestClass();

        //when
        var firstResult = await cacheTestClass.CachedAsyncProperty;
        var cachedResult = await cacheTestClass.CachedAsyncProperty;

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(firstResult, Is.EqualTo(1));
            Assert.That(cachedResult, Is.EqualTo(1));
            Assert.That(cacheTestClass.AsyncPropertyExecutionCount, Is.EqualTo(1));
        }
    }

    [Test]
    public async Task Should_Execute_Asynchronous_Method_Again_After_Cache_Expiration()
    {
        //given
        var cacheTestClass = new CacheTestClass();

        //when
        var firstResult = await cacheTestClass.ExecuteAsyncWithExpiration();
        var cachedResult = await cacheTestClass.ExecuteAsyncWithExpiration();
        await Task.Delay(TimeSpan.FromMilliseconds(350));
        var refreshedResult = await cacheTestClass.ExecuteAsyncWithExpiration();

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(firstResult, Is.EqualTo(1));
            Assert.That(cachedResult, Is.EqualTo(1));
            Assert.That(refreshedResult, Is.EqualTo(2));
            Assert.That(cacheTestClass.AsyncExpiringMethodExecutionCount, Is.EqualTo(2));
        }
    }

    [Test]
    public async Task Should_Evict_Asynchronous_Cached_Entries_When_Cache_Limit_Is_Exceeded()
    {
        //given
        var cacheTestClass = new CacheTestClass();

        //when
        var firstResult = await cacheTestClass.ExecuteAsyncWithSizeLimit(1);
        var secondResult = await cacheTestClass.ExecuteAsyncWithSizeLimit(2);
        await cacheTestClass.ExecuteAsyncWithSizeLimit(1);
        await cacheTestClass.ExecuteAsyncWithSizeLimit(2);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(firstResult, Is.EqualTo(2));
            Assert.That(secondResult, Is.EqualTo(4));
            Assert.That(cacheTestClass.AsyncSizeLimitedMethodExecutionCount, Is.EqualTo(4));
        }
    }

    [Test]
    public async Task Should_Evict_Oldest_Asynchronous_Entries_When_Memory_Limit_Is_Exceeded()
    {
        //given
        var cacheTestClass = new CacheTestClass();

        //when
        var firstResult = await cacheTestClass.ExecuteAsyncWithMemoryLimit(1);
        var cachedFirstResult = await cacheTestClass.ExecuteAsyncWithMemoryLimit(1);
        var secondResult = await cacheTestClass.ExecuteAsyncWithMemoryLimit(2);
        var cachedSecondResult = await cacheTestClass.ExecuteAsyncWithMemoryLimit(2);
        var reloadedFirstResult = await cacheTestClass.ExecuteAsyncWithMemoryLimit(1);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(firstResult, Is.EqualTo(cachedFirstResult));
            Assert.That(secondResult, Is.EqualTo(cachedSecondResult));
            Assert.That(reloadedFirstResult, Is.EqualTo(firstResult));
            Assert.That(cacheTestClass.AsyncMemoryLimitedMethodExecutionCount, Is.EqualTo(3));
        }
    }

    [Test]
    public async Task Should_Throw_When_Single_Asynchronous_Entry_Exceeds_Memory_Limit()
    {
        //given
        var cacheTestClass = new CacheTestClass();

        //when
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => cacheTestClass.ExecuteAsyncExceedingMemoryLimit(1));

        // then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(exception!.Message, Does.Contain("MemoryLimit").Or.Contain("bytes"));
            Assert.That(cacheTestClass.AsyncMemoryLimitExceededMethodExecutionCount, Is.EqualTo(1));
        }
    }
}
