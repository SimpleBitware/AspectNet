using SimpleBitware.AspectNet.Tests.Library.TestClasses;

namespace SimpleBitware.AspectNet.Tests.End2End.Attributes;

/// <summary>
/// Tests caching of woven synchronous and asynchronous methods.
/// </summary>
public class CacheAttributeTests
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
            Assert.That(cacheTestClass.MethodExecutionCount, Is.EqualTo(2));
        }
    }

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
}
