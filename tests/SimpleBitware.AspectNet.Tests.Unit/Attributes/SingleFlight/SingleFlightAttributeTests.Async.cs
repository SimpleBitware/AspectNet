using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Attributes;
using SimpleBitware.AspectNet.Tests.Unit.Helpers;

namespace SimpleBitware.AspectNet.Tests.Unit.Attributes.SingleFlight;

public partial class SingleFlightAttributeTests
{
    [Test]
    public async Task OnSuccess_Should_Share_Result_When_TaskOfT_Calls_Are_Concurrent()
    {
        //given
        var attribute = new SingleFlightAttribute();
        var memberName = Guid.NewGuid().ToString("N");
        var leaderContext = SingleFlightTestContextFactory.Create(typeof(Task<int>), memberName);
        var followerContext = SingleFlightTestContextFactory.Create(typeof(Task<int>), memberName);

        //when
        attribute.OnEntry(leaderContext);
        attribute.OnEntry(followerContext);
        leaderContext.ReturnValue = 42;
        attribute.OnSuccess(leaderContext);
        attribute.OnSuccess(followerContext);
        attribute.OnExit(leaderContext);
        attribute.OnExit(followerContext);
        var result = await (Task<int>)followerContext.ReturnValue!;

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(leaderContext.SkipMethodExecution, Is.False);
            Assert.That(followerContext.SkipMethodExecution, Is.True);
            Assert.That(result, Is.EqualTo(42));
        }
    }

    [Test]
    public async Task OnSuccess_Should_Complete_Follower_When_Task_Calls_Are_Concurrent()
    {
        //given
        var attribute = new SingleFlightAttribute();
        var memberName = Guid.NewGuid().ToString("N");
        var leaderContext = SingleFlightTestContextFactory.Create(typeof(Task), memberName);
        var followerContext = SingleFlightTestContextFactory.Create(typeof(Task), memberName);

        //when
        attribute.OnEntry(leaderContext);
        attribute.OnEntry(followerContext);
        leaderContext.ReturnValue = null;
        attribute.OnSuccess(leaderContext);
        attribute.OnSuccess(followerContext);
        attribute.OnExit(leaderContext);
        attribute.OnExit(followerContext);
        await (Task)followerContext.ReturnValue!;

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(leaderContext.SkipMethodExecution, Is.False);
            Assert.That(followerContext.SkipMethodExecution, Is.True);
        }
    }

    [Test]
    public async Task OnException_Should_Propagate_Leader_Exception_When_TaskOfT_Calls_Are_Concurrent()
    {
        //given
        var attribute = new SingleFlightAttribute();
        var memberName = Guid.NewGuid().ToString("N");
        var leaderContext = SingleFlightTestContextFactory.Create(typeof(Task<int>), memberName);
        var followerContext = SingleFlightTestContextFactory.Create(typeof(Task<int>), memberName);
        var originalException = new InvalidOperationException("leader failure");

        //when
        attribute.OnEntry(leaderContext);
        attribute.OnEntry(followerContext);
        leaderContext.Exception = originalException;
        attribute.OnException(leaderContext);
        attribute.OnExit(leaderContext);
        attribute.OnExit(followerContext);
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await (Task<int>)followerContext.ReturnValue!);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(ReferenceEquals(exception, originalException), Is.True);
            Assert.That(followerContext.SkipMethodExecution, Is.True);
        }
    }

    [Test]
    public async Task OnEntry_Should_Cancel_Only_The_Follower_Task_When_Its_Token_Is_Canceled()
    {
        //given
        var attribute = new SingleFlightAttribute();
        var memberName = Guid.NewGuid().ToString("N");
        using var canceledCaller = new CancellationTokenSource();
        using var activeCaller = new CancellationTokenSource();
        var leaderContext = SingleFlightTestContextFactory.Create(
            typeof(Task<int>),
            memberName,
            ("cancellationToken", new AspectNetParameterInfo(typeof(CancellationToken), CancellationToken.None)));
        var canceledFollowerContext = SingleFlightTestContextFactory.Create(
            typeof(Task<int>),
            memberName,
            ("cancellationToken", new AspectNetParameterInfo(typeof(CancellationToken), canceledCaller.Token)));
        var activeFollowerContext = SingleFlightTestContextFactory.Create(
            typeof(Task<int>),
            memberName,
            ("cancellationToken", new AspectNetParameterInfo(typeof(CancellationToken), activeCaller.Token)));

        attribute.OnEntry(leaderContext);
        var executionToken = (CancellationToken)leaderContext.Parameters["cancellationToken"].ParameterValue!;
        attribute.OnEntry(canceledFollowerContext);
        attribute.OnEntry(activeFollowerContext);

        //when
        await canceledCaller.CancelAsync();
        var canceledTask = (Task<int>)canceledFollowerContext.ReturnValue!;
        var activeTask = (Task<int>)activeFollowerContext.ReturnValue!;
        var canceledException = await Assert.ThrowsAsync<OperationCanceledException>(async () => await canceledTask);
        Assert.That(executionToken.IsCancellationRequested, Is.False);

        leaderContext.ReturnValue = 7;
        attribute.OnSuccess(leaderContext);
        attribute.OnExit(leaderContext);
        attribute.OnExit(canceledFollowerContext);
        attribute.OnExit(activeFollowerContext);
        var activeResult = await activeTask;

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(canceledException, Is.Not.Null);
            Assert.That(canceledException!.CancellationToken, Is.EqualTo(canceledCaller.Token));
            Assert.That(activeResult, Is.EqualTo(7));
            Assert.That(executionToken.IsCancellationRequested, Is.False);
        }
    }

    [Test]
    public void OnEntry_Should_Throw_And_Skip_Execution_When_Async_Call_Is_PreCanceled()
    {
        //given
        var attribute = new SingleFlightAttribute();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var context = SingleFlightTestContextFactory.Create(
            typeof(Task<int>),
            Guid.NewGuid().ToString(),
            parameters: [("cancellationToken", new AspectNetParameterInfo(typeof(CancellationToken), cancellation.Token))]);

        //when
        var exception = Assert.Throws<OperationCanceledException>(() => attribute.OnEntry(context));

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(exception!.CancellationToken, Is.EqualTo(cancellation.Token));
            Assert.That(context.SkipMethodExecution, Is.True);
        }
    }

    [Test]
    public void OnEntry_Should_Reject_ValueTask_Return_Type()
    {
        //given
        var attribute = new SingleFlightAttribute();
        var memberName = Guid.NewGuid().ToString("N");
        var context = SingleFlightTestContextFactory.Create(
            typeof(ValueTask<int>), 
            memberName);

        //when / then
        Assert.Throws<NotSupportedException>(() => attribute.OnEntry(context));
    }
}
