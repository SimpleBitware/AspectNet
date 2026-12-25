using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Attributes;
using SimpleBitware.AspectNet.Tests.Unit.Helpers;

namespace SimpleBitware.AspectNet.Tests.Unit.Attributes.Cache;

public partial class CacheAttributeTests
{
    [Test]
    public async Task OnSuccess_Should_Cache_Completed_TaskOfT_Result()
    {
        //given
        var attribute = new CacheAttribute();
        var memberName = Guid.NewGuid().ToString("N");
        var instance = new object();
        var firstContext = CacheTestContextFactory.Create(typeof(int), memberName, instance, ("value", new AspectNetParameterInfo(typeof(int), 42)));
        var secondContext = CacheTestContextFactory.Create(typeof(int), memberName, instance, ("value", new AspectNetParameterInfo(typeof(int), 42)));

        //when
        attribute.OnEntry(firstContext);
        firstContext.ReturnValue = Task.FromResult(17);
        attribute.OnSuccess(firstContext);
        attribute.OnExit(firstContext);
        attribute.OnEntry(secondContext);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(secondContext.SkipMethodExecution, Is.True);
            Assert.That(await (Task<int>)secondContext.ReturnValue!, Is.EqualTo(17));
        }
    }

    [Test]
    public async Task OnSuccess_Should_Cache_Result_When_Incomplete_TaskOfT_Completes()
    {
        //given
        var attribute = new CacheAttribute();
        var memberName = Guid.NewGuid().ToString("N");
        var instance = new object();
        var firstContext = CacheTestContextFactory.Create(typeof(int), memberName, instance, ("value", new AspectNetParameterInfo(typeof(int), 42)));
        var secondContext = CacheTestContextFactory.Create(typeof(int), memberName, instance, ("value", new AspectNetParameterInfo(typeof(int), 42)));
        var completion = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);

        //when
        attribute.OnEntry(firstContext);
        firstContext.ReturnValue = completion.Task;
        attribute.OnSuccess(firstContext);
        completion.SetResult(23);
        await completion.Task;
        await Task.Delay(10);
        attribute.OnEntry(secondContext);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(secondContext.SkipMethodExecution, Is.True);
            Assert.That(await (Task<int>)secondContext.ReturnValue!, Is.EqualTo(23));
        }
    }

    [Test]
    public async Task OnSuccess_Should_Not_Cache_Faulted_TaskOfT_Result()
    {
        //given
        var attribute = new CacheAttribute();
        var memberName = Guid.NewGuid().ToString("N");
        var instance = new object();
        var firstContext = CacheTestContextFactory.Create(typeof(Task<int>), memberName, instance);
        var secondContext = CacheTestContextFactory.Create(typeof(Task<int>), memberName, instance);
        var faultedTask = Task.FromException<int>(new InvalidOperationException("failure"));

        //when
        attribute.OnEntry(firstContext);
        firstContext.ReturnValue = faultedTask;
        attribute.OnSuccess(firstContext);
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await faultedTask);
        attribute.OnEntry(secondContext);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(secondContext.SkipMethodExecution, Is.False);
            Assert.That(secondContext.ReturnValue, Is.Null);
        }
    }

    [Test]
    public void OnEntry_Should_Ignore_CancellationToken_In_Async_Cache_Key()
    {
        //given
        var attribute = new CacheAttribute();
        var memberName = Guid.NewGuid().ToString("N");
        var instance = new object();
        using var firstCancellation = new CancellationTokenSource();
        using var secondCancellation = new CancellationTokenSource();
        secondCancellation.Cancel();
        var firstContext = CacheTestContextFactory.Create(
            typeof(Task<int>),
            memberName,
            instance,
            ("value", new AspectNetParameterInfo(typeof(int), 42)),
            ("cancellationToken", new AspectNetParameterInfo(typeof(CancellationToken), firstCancellation.Token)));
        var secondContext = CacheTestContextFactory.Create(
            typeof(Task<int>),
            memberName,
            instance,
            ("value", new AspectNetParameterInfo(typeof(int), 42)),
            ("cancellationToken", new AspectNetParameterInfo(typeof(CancellationToken), secondCancellation.Token)));

        //when
        attribute.OnEntry(firstContext);
        firstContext.ReturnValue = Task.FromResult(17);
        attribute.OnSuccess(firstContext);
        attribute.OnEntry(secondContext);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(secondContext.SkipMethodExecution, Is.True);
            Assert.That(secondContext.ReturnValue, Is.AssignableTo<Task<int>>());
        }
    }
}
