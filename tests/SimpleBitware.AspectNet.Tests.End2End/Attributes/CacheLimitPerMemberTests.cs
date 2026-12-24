using SimpleBitware.AspectNet.Tests.Library.TestClasses;

namespace SimpleBitware.AspectNet.Tests.End2End.Attributes;

[TestFixture]
public class CacheLimitPerMemberTests
{
    [Test]
    public void Should_Not_Evict_MethodA_Instance_Cache_When_MethodB_Instance_Cache_Is_Called()
    {
        //given
        var input = Random.Shared.Next();
        var testClass = new CacheLimitPerMemberTestClass();
        testClass.MethodAInstanceCache(input);
        testClass.MethodBInstanceCache(input);

        //when
        testClass.MethodAInstanceCache(input);

        //then
        Assert.That(testClass.MethodAInstanceExecutionCount, Is.EqualTo(1), "MethodA should have its own cache and not be evicted by MethodB");
    }

    [Test]
    public void Should_Evict_MethodA_Instance_Cache_When_Size_Limit_Is_Exceeded()
    {
        //given
        var input1 = Random.Shared.Next();
        var input2 = Random.Shared.Next();
        var testClass = new CacheLimitPerMemberTestClass();
        testClass.MethodAInstanceCache(input1);
        testClass.MethodAInstanceCache(input2);

        //when
        testClass.MethodAInstanceCache(input1);

        //then
        Assert.That(testClass.MethodAInstanceExecutionCount, Is.EqualTo(3));
    }

    [Test]
    public void Should_Not_Evict_MethodB_Instance_Cache_When_MethodA_Instance_Cache_Is_Called()
    {
        //given
        var input1 = Random.Shared.Next();
        var input2 = Random.Shared.Next();
        var testClass = new CacheLimitPerMemberTestClass();
        testClass.MethodBInstanceCache(input1);
        testClass.MethodAInstanceCache(input1);
        testClass.MethodAInstanceCache(input2);

        //when
        testClass.MethodBInstanceCache(input1);

        //then
        Assert.That(testClass.MethodBInstanceExecutionCount, Is.EqualTo(1), "MethodB should have its own cache and not be evicted by MethodA");
    }

    [Test]
    public void Should_Not_Evict_MethodA_Instance_Cache_When_Another_Class_MethodB_Instance_Cache_Is_Called()
    {
        //given
        var input = Random.Shared.Next();
        var testClass = new CacheLimitPerMemberTestClass();
        var anotherTestClass = new AnotherCacheLimitPerMemberTestClass();
        testClass.MethodAInstanceCache(input);
        anotherTestClass.MethodAInstanceCache(input);

        //when
        testClass.MethodAInstanceCache(input);

        //then
        Assert.That(testClass.MethodAInstanceExecutionCount, Is.EqualTo(1), "testClass.MethodA should not be affected by anotherTestClass.MethodA");
    }

    [Test]
    public void Should_Share_MethodA_Shared_Cache_Across_Instances()
    {
        //given
        var input = Random.Shared.Next();
        var firstInstance = new CacheLimitPerMemberTestClass();
        var secondInstance = new CacheLimitPerMemberTestClass();

        //when
        var firstResult = firstInstance.MethodASharedCache(input);
        var secondResult = secondInstance.MethodASharedCache(input);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(secondResult, Is.EqualTo(firstResult));
            Assert.That(firstInstance.MethodASharedExecutionCount, Is.EqualTo(1));
            Assert.That(secondInstance.MethodASharedExecutionCount, Is.Zero);
        }
    }

    [Test]
    public void Should_Not_Evict_MethodA_Shared_Cache_When_MethodB_Shared_Cache_Is_Called()
    {
        //given
        var input = Random.Shared.Next();
        var firstInstance = new CacheLimitPerMemberTestClass();
        var secondInstance = new CacheLimitPerMemberTestClass();
        firstInstance.MethodASharedCache(input);
        secondInstance.MethodBSharedCache(input);

        //when
        firstInstance.MethodASharedCache(input);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(firstInstance.MethodASharedExecutionCount, Is.EqualTo(1), "MethodASharedCache should have its own shared cache bucket and not be evicted by MethodBSharedCache");
            Assert.That(secondInstance.MethodBSharedExecutionCount, Is.EqualTo(1), "MethodBSharedCache should have its own shared cache bucket and not be evicted by MethodASharedCache");
        }
    }

    [Test]
    public void Should_Evict_MethodB_Shared_Cache_Across_Instances_When_Size_Limit_Is_Exceeded()
    {
        //given
        var input1 = Random.Shared.Next();
        var input2 = Random.Shared.Next();
        var firstInstance = new CacheLimitPerMemberTestClass();
        var secondInstance = new CacheLimitPerMemberTestClass();
        firstInstance.MethodBSharedCache(input1);
        secondInstance.MethodBSharedCache(input2);

        //when
        var result = firstInstance.MethodBSharedCache(input1);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(firstInstance.MethodBSharedExecutionCount + secondInstance.MethodBSharedExecutionCount, Is.EqualTo(3));
            Assert.That(result, Is.EqualTo(input1 + 2));
        }
    }
}
