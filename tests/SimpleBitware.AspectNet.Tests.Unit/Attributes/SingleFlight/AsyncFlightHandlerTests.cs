using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Tests.Unit.Extensions;
using SimpleBitware.AspectNet.Tests.Unit.Helpers;

namespace SimpleBitware.AspectNet.Tests.Unit.Attributes.SingleFlight;

public class AsyncFlightHandlerTests
{
    [Test]
    public async Task OnEntry_Should_Join_Active_Flight_And_Receive_Leader_Result()
    {
        //given
        var memberName = Guid.NewGuid().ToString();
        var leaderContext = SingleFlightTestContextFactory.Create(typeof(Task<int>), memberName);
        var followerContext = SingleFlightTestContextFactory.Create(typeof(Task<int>), memberName);
        var leaderHandler = AsyncFlightHandlerFactory.Create(leaderContext, typeof(int));
        var followerHandler = AsyncFlightHandlerFactory.Create(followerContext, typeof(int));

        //when
        leaderHandler.OnEntry(leaderContext);
        followerHandler.OnEntry(followerContext);
        leaderContext.ReturnValue = 15;
        leaderHandler.OnSuccess(leaderContext);
        followerHandler.OnSuccess(followerContext);
        leaderHandler.OnExit(leaderContext);
        followerHandler.OnExit(followerContext);
        var result = await (Task<int>)followerContext.ReturnValue!;

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(leaderContext.SkipMethodExecution, Is.False);
            Assert.That(followerContext.SkipMethodExecution, Is.True);
            Assert.That(result, Is.EqualTo(15));
        }
    }

    [Test]
    public async Task OnException_Should_Propagate_Leader_Exception_To_Followers()
    {
        //given
        var memberName = Guid.NewGuid().ToString();
        var leaderContext = SingleFlightTestContextFactory.Create(typeof(Task<int>), memberName);
        var followerContext = SingleFlightTestContextFactory.Create(typeof(Task<int>), memberName);
        var leaderHandler = AsyncFlightHandlerFactory.Create(leaderContext, typeof(int));
        var followerHandler = AsyncFlightHandlerFactory.Create(followerContext, typeof(int));
        var originalException = new InvalidOperationException("leader failure");

        //when
        leaderHandler.OnEntry(leaderContext);
        followerHandler.OnEntry(followerContext);
        leaderContext.Exception = originalException;
        leaderHandler.OnException(leaderContext);
        leaderHandler.OnExit(leaderContext);
        followerHandler.OnExit(followerContext);
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await (Task<int>)followerContext.ReturnValue!);

        //then
        Assert.That(ReferenceEquals(exception, originalException), Is.True);
    }

    [Test]
    public void OnEntry_Should_Reject_PreCanceled_Caller()
    {
        //given
        using var cancellationTokenSource = new CancellationTokenSource();
        cancellationTokenSource.Cancel();
        
        const string cancellationTokenName = "cancellationToken";
        var context = SingleFlightTestContextFactory.Create(
            typeof(Task<int>),
            Guid.NewGuid().ToString(),
            parameters: [(cancellationTokenName, new AspectNetParameterInfo(typeof(CancellationToken), cancellationTokenSource.Token))]);
        var handler = AsyncFlightHandlerFactory.Create(context, typeof(int), cancellationTokenSource.Token, cancellationTokenName);

        //when
        var exception = Assert.Throws<OperationCanceledException>(() => handler.OnEntry(context));

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(exception!.CancellationToken, Is.EqualTo(cancellationTokenSource.Token));
            Assert.That(context.SkipMethodExecution, Is.True);
        }
    }

    [Test]
    public async Task OnEntry_Should_Isolate_Canceled_Follower_From_Leader_Execution()
    {
        //given
        using var cancellationTokenSource = new CancellationTokenSource();
        var memberName = Guid.NewGuid().ToString();
        const string parameterName = "cancellationToken";
        var leaderContext = SingleFlightTestContextFactory.Create(typeof(Task<int>), memberName, [(parameterName, new AspectNetParameterInfo(typeof(CancellationToken), CancellationToken.None))]);
        var followerContext = SingleFlightTestContextFactory.Create(typeof(Task<int>), memberName);
        var leaderHandler = AsyncFlightHandlerFactory.Create(leaderContext, typeof(int), CancellationToken.None, parameterName);
        var followerHandler = AsyncFlightHandlerFactory.Create(followerContext, typeof(int), cancellationTokenSource.Token, parameterName);

        leaderHandler.OnEntry(leaderContext);
        followerHandler.OnEntry(followerContext);
        var executionToken = (CancellationToken)leaderContext.Parameters[parameterName].ParameterValue!;

        //when
        await cancellationTokenSource.CancelAsync();
        var followerTask = (Task<int>)followerContext.ReturnValue!;
        var canceledException = await Assert.ThrowsAsync<OperationCanceledException>(async () => await followerTask);
        leaderContext.ReturnValue = 6;
        leaderHandler.OnSuccess(leaderContext);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(canceledException, Is.Not.Null);
            Assert.That(canceledException!.CancellationToken, Is.EqualTo(cancellationTokenSource.Token));
            Assert.That(executionToken.IsCancellationRequested, Is.False);
        }
    }

    [Test]
    public async Task OnExit_Should_Fail_Followers_If_Leader_Has_No_Outcome()
    {
        //given
        var memberName = Guid.NewGuid().ToString();
        var leaderContext = SingleFlightTestContextFactory.Create(typeof(Task<int>), memberName);
        var followerContext = SingleFlightTestContextFactory.Create(typeof(Task<int>), memberName);
        var leaderHandler = AsyncFlightHandlerFactory.Create(leaderContext, typeof(int));
        var followerHandler = AsyncFlightHandlerFactory.Create(followerContext, typeof(int));
        leaderHandler.OnEntry(leaderContext);
        followerHandler.OnEntry(followerContext);

        //when
        leaderHandler.OnExit(leaderContext);
        var followerException = await Assert.ThrowsAsync<InvalidOperationException>(async () => await (Task<int>)followerContext.ReturnValue!);

        //then
        Assert.That(followerException!.Message, Does.Contain(followerContext.GetUniqueMethodExecutionReference().GetHashCode().ToString()));
    }
}
