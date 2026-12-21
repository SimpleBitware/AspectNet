using SimpleBitware.AspectNet.Tests.Library.TestClasses;

namespace SimpleBitware.AspectNet.Tests.End2End.Attributes;

public partial class CacheAttributeTests
{
    [Test]
    public void Should_Cache_Synchronous_Method_Results_By_Parameter_Value()
    {
        //given
        var cacheTestClass = new CacheTestClass();

        //when
        var firstResult = cacheTestClass.Execute(3);
        var cachedResult = cacheTestClass.Execute(3);
        var differentParameterResult = cacheTestClass.Execute(4);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(firstResult, Is.EqualTo(4));
            Assert.That(cachedResult, Is.EqualTo(4));
            Assert.That(differentParameterResult, Is.EqualTo(6));
            Assert.That(cacheTestClass.SyncMethodExecutionCount, Is.EqualTo(2));
        }
    }

    [Test]
    public void Should_Cache_Synchronous_Property_Result()
    {
        //given
        var cacheTestClass = new CacheTestClass();

        //when
        var firstResult = cacheTestClass.CachedProperty;
        var cachedResult = cacheTestClass.CachedProperty;

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(firstResult, Is.EqualTo(1));
            Assert.That(cachedResult, Is.EqualTo(1));
            Assert.That(cacheTestClass.SyncPropertyExecutionCount, Is.EqualTo(1));
        }
    }

    [Test]
    public void Should_Execute_Synchronous_Method_Again_After_Cache_Expiration()
    {
        //given
        var cacheTestClass = new CacheTestClass();

        //when
        var firstResult = cacheTestClass.ExecuteWithExpiration();
        var cachedResult = cacheTestClass.ExecuteWithExpiration();
        Thread.Sleep(TimeSpan.FromMilliseconds(350));
        var refreshedResult = cacheTestClass.ExecuteWithExpiration();

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(firstResult, Is.EqualTo(1));
            Assert.That(cachedResult, Is.EqualTo(1));
            Assert.That(refreshedResult, Is.EqualTo(2));
            Assert.That(cacheTestClass.ExpiringMethodExecutionCount, Is.EqualTo(2));
        }
    }

    [Test]
    public void Should_Evict_Cached_Entries_When_Cache_Limit_Is_Exceeded()
    {
        //given
        var cacheTestClass = new CacheTestClass();

        //when
        var firstResult = cacheTestClass.ExecuteWithSizeLimit(1);
        var cachedFirstResult = cacheTestClass.ExecuteWithSizeLimit(1);
        var secondResult = cacheTestClass.ExecuteWithSizeLimit(2);
        cacheTestClass.ExecuteWithSizeLimit(1);
        cacheTestClass.ExecuteWithSizeLimit(2);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(firstResult, Is.EqualTo(2));
            Assert.That(cachedFirstResult, Is.EqualTo(2));
            Assert.That(secondResult, Is.EqualTo(4));
            Assert.That(cacheTestClass.SizeLimitedMethodExecutionCount, Is.EqualTo(3));
        }
    }
}
