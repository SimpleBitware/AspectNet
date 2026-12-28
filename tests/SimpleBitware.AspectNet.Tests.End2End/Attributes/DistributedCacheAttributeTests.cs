using SimpleBitware.AspectNet.Tests.End2End.Helpers;
using SimpleBitware.AspectNet.Tests.Library.TestClasses;

namespace SimpleBitware.AspectNet.Tests.End2End.Attributes;

/// <summary>
/// Tests distributed caching of woven methods.
/// </summary>
public class DistributedCacheAttributeTests
{
    [OneTimeSetUp]
    public void OneTimeSetUp() => AspectTestContext.Initialize();

    [Test]
    public void Execute_Should_Cache_Result_When_Parameter_Values_Match()
    {
        //given
        var cacheTestClass = new DistributedCacheTestClass();
        var operationId = Guid.NewGuid();

        //when
        var firstResult = cacheTestClass.Execute(operationId, 3);
        var cachedResult = cacheTestClass.Execute(operationId, 3);
        var differentParameterResult = cacheTestClass.Execute(operationId, 4);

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
    public async Task ExecuteAsync_Should_Cache_Result_When_Parameter_Values_Match()
    {
        //given
        var cacheTestClass = new DistributedCacheTestClass();
        var operationId = Guid.NewGuid();

        //when
        var firstResult = await cacheTestClass.ExecuteAsync(operationId, 3);
        var cachedResult = await cacheTestClass.ExecuteAsync(operationId, 3);
        var differentParameterResult = await cacheTestClass.ExecuteAsync(operationId, 4);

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
