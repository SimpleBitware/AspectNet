using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Attributes;
using SimpleBitware.AspectNet.Tests.Unit.Helpers;

namespace SimpleBitware.AspectNet.Tests.Unit.Attributes.Cache;

public partial class CacheAttributeTests
{
    [Test]
    public void OnEntry_Should_Cache_Synchronous_Result_And_Return_Cached_Value()
    {
        //given
        var attribute = new CacheAttribute();
        var memberName = Guid.NewGuid().ToString("N");
        var instance = new object();
        var firstContext = CacheTestContextFactory.Create(typeof(int), memberName, instance, ("value", new AspectNetParameterInfo(typeof(int), 42)));
        var secondContext = CacheTestContextFactory.Create(typeof(int), memberName, instance, ("value", new AspectNetParameterInfo(typeof(int), 42)));

        //when
        attribute.OnEntry(firstContext);
        firstContext.ReturnValue = 17;
        attribute.OnSuccess(firstContext);
        attribute.OnExit(firstContext);
        attribute.OnEntry(secondContext);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(firstContext.SkipMethodExecution, Is.False);
            Assert.That(firstContext.Data, Does.Not.ContainKey(nameof(CacheAttribute)));
            Assert.That(secondContext.SkipMethodExecution, Is.True);
            Assert.That(secondContext.ReturnValue, Is.EqualTo(17));
        }
    }

    [Test]
    public void OnEntry_Should_Not_Share_Synchronous_Result_For_Different_Parameter_Value()
    {
        //given
        var attribute = new CacheAttribute();
        var memberName = Guid.NewGuid().ToString("N");
        var instance = new object();
        var firstContext = CacheTestContextFactory.Create(typeof(int), memberName, instance, ("value", new AspectNetParameterInfo(typeof(int), 42)));
        var secondContext = CacheTestContextFactory.Create(typeof(int), memberName, instance, ("value", new AspectNetParameterInfo(typeof(int), 43)));

        //when
        attribute.OnEntry(firstContext);
        firstContext.ReturnValue = 17;
        attribute.OnSuccess(firstContext);
        attribute.OnEntry(secondContext);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(firstContext.SkipMethodExecution, Is.False);
            Assert.That(secondContext.SkipMethodExecution, Is.False);
            Assert.That(secondContext.ReturnValue, Is.Null);
        }
    }

    [Test]
    public void OnException_Should_Remove_Pending_Synchronous_Cache_Write()
    {
        //given
        var attribute = new CacheAttribute();
        var memberName = Guid.NewGuid().ToString("N");
        var instance = new object();
        var firstContext = CacheTestContextFactory.Create(typeof(int), memberName, instance, ("value", new AspectNetParameterInfo(typeof(int), 42)));
        var secondContext = CacheTestContextFactory.Create(typeof(int), memberName, instance, ("value", new AspectNetParameterInfo(typeof(int), 42)));

        attribute.OnEntry(firstContext);
        firstContext.Exception = new InvalidOperationException("failure");

        //when
        attribute.OnException(firstContext);
        attribute.OnEntry(secondContext);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(firstContext.Data, Does.Not.ContainKey(nameof(CacheAttribute)));
            Assert.That(secondContext.SkipMethodExecution, Is.False);
            Assert.That(secondContext.ReturnValue, Is.Null);
        }
    }

    [Test]
    public void OnExit_Should_Remove_Pending_Cache_Write_Without_Storing_Result()
    {
        //given
        var attribute = new CacheAttribute();
        var memberName = Guid.NewGuid().ToString("N");
        var instance = new object();
        var firstContext = CacheTestContextFactory.Create(typeof(int), memberName, instance);
        var secondContext = CacheTestContextFactory.Create(typeof(int), memberName, instance);

        attribute.OnEntry(firstContext);
        firstContext.ReturnValue = 17;

        //when
        attribute.OnExit(firstContext);
        attribute.OnEntry(secondContext);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(firstContext.Data, Does.Not.ContainKey(nameof(CacheAttribute)));
            Assert.That(secondContext.SkipMethodExecution, Is.False);
            Assert.That(secondContext.ReturnValue, Is.Null);
        }
    }

    [Test]
    public void OnEntry_Should_Not_Cache_Void_Or_NonGenericTask_Return_Type()
    {
        //given
        var attribute = new CacheAttribute();
        var voidContext = CacheTestContextFactory.Create(typeof(void), Guid.NewGuid().ToString("N"));
        var taskContext = CacheTestContextFactory.Create(typeof(Task), Guid.NewGuid().ToString("N"));

        //when
        attribute.OnEntry(voidContext);
        attribute.OnEntry(taskContext);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(voidContext.SkipMethodExecution, Is.False);
            Assert.That(taskContext.SkipMethodExecution, Is.False);
            Assert.That(voidContext.Data, Is.Empty);
            Assert.That(taskContext.Data, Is.Empty);
        }
    }

    [Test]
    public void Should_Parse_Duration_And_Validate_Limits()
    {
        //given / when
        var attribute = new CacheAttribute
        {
            Duration = "00:05:30",
            SizeLimit = 10,
            MemoryLimit = 1024
        };

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(attribute.Duration, Is.EqualTo("00:05:30"));
            Assert.That(attribute.SizeLimit, Is.EqualTo(10));
            Assert.That(attribute.MemoryLimit, Is.EqualTo(1024));
            Assert.Throws<ArgumentOutOfRangeException>(() => attribute.SizeLimit = 0);
            Assert.Throws<ArgumentOutOfRangeException>(() => attribute.MemoryLimit = 0);
        }
    }
}
