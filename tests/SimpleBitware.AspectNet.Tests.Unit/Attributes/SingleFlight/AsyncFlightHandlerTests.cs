using SimpleBitware.AspectNet.Attributes.SingleFlight;

namespace SimpleBitware.AspectNet.Tests.Unit.Attributes.SingleFlight;

public class AsyncFlightHandlerTests
{
    [Test]
    public async Task OnEntry_Should_Join_Active_Flight_And_Receive_Leader_Result()
    {
        //given
        var flightKey = Guid.NewGuid().ToString("N");
        var leaderHandler = CreateHandler(flightKey, typeof(int));
        var followerHandler = CreateHandler(flightKey, typeof(int));
        var leaderContext = SingleFlightTestContextFactory.Create(typeof(Task<int>));
        var followerContext = SingleFlightTestContextFactory.Create(typeof(Task<int>));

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
        var flightKey = Guid.NewGuid().ToString("N");
        var leaderHandler = CreateHandler(flightKey, typeof(int));
        var followerHandler = CreateHandler(flightKey, typeof(int));
        var leaderContext = SingleFlightTestContextFactory.Create(typeof(Task<int>));
        var followerContext = SingleFlightTestContextFactory.Create(typeof(Task<int>));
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
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var handler = new AsyncFlightHandler(
            Guid.NewGuid().ToString("N"),
            typeof(int),
            cancellation.Token,
            "cancellationToken");
        var context = SingleFlightTestContextFactory.Create(
            typeof(Task<int>),
            parameters: [("cancellationToken", cancellation.Token)]);

        //when
        var exception = Assert.Throws<OperationCanceledException>(() => handler.OnEntry(context));

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(exception!.CancellationToken, Is.EqualTo(cancellation.Token));
            Assert.That(context.SkipMethodExecution, Is.True);
        }
    }

    [Test]
    public async Task OnEntry_Should_Isolate_Canceled_Follower_From_Leader_Execution()
    {
        //given
        using var cancellation = new CancellationTokenSource();
        var flightKey = Guid.NewGuid().ToString("N");
        var leaderHandler = new AsyncFlightHandler(
            flightKey,
            typeof(int),
            CancellationToken.None,
            "cancellationToken");
        var followerHandler = new AsyncFlightHandler(
            flightKey,
            typeof(int),
            cancellation.Token,
            null);
        var leaderContext = SingleFlightTestContextFactory.Create(
            typeof(Task<int>),
            parameters: [("cancellationToken", CancellationToken.None)]);
        var followerContext = SingleFlightTestContextFactory.Create(typeof(Task<int>));

        leaderHandler.OnEntry(leaderContext);
        followerHandler.OnEntry(followerContext);
        var executionToken = (CancellationToken)leaderContext.Parameters["cancellationToken"]!;

        //when
        await cancellation.CancelAsync();
        var followerTask = (Task<int>)followerContext.ReturnValue!;
        var canceledException = await Assert.ThrowsAsync<OperationCanceledException>(async () => await followerTask);
        leaderContext.ReturnValue = 6;
        leaderHandler.OnSuccess(leaderContext);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(canceledException.CancellationToken, Is.EqualTo(cancellation.Token));
            Assert.That(executionToken.IsCancellationRequested, Is.False);
        }
    }

    [Test]
    public async Task OnExit_Should_Fail_Followers_If_Leader_Has_No_Outcome()
    {
        //given
        var flightKey = Guid.NewGuid().ToString("N");
        var leaderHandler = CreateHandler(flightKey, typeof(int));
        var followerHandler = CreateHandler(flightKey, typeof(int));
        var leaderContext = SingleFlightTestContextFactory.Create(typeof(Task<int>));
        var followerContext = SingleFlightTestContextFactory.Create(typeof(Task<int>));
        leaderHandler.OnEntry(leaderContext);
        followerHandler.OnEntry(followerContext);

        //when
        leaderHandler.OnExit(leaderContext);
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await (Task<int>)followerContext.ReturnValue!);

        //then
        Assert.That(exception.Message, Does.Contain(flightKey));
    }

    private static AsyncFlightHandler CreateHandler(string key, Type? resultType)
        => new(key, resultType, CancellationToken.None, null);
}
