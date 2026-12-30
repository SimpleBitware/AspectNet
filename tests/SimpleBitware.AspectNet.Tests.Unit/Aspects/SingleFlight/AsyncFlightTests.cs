using SimpleBitware.AspectNet.Aspects.SingleFlight.Runtime;

namespace SimpleBitware.AspectNet.Tests.Unit.Aspects.SingleFlight;

public class AsyncFlightTests
{
    [Test]
    public async Task AttachResult_Should_Return_Generic_Result_To_Callers()
    {
        //given
        using var flight = new AsyncFlight();

        //when
        flight.AttachResult(typeof(int), 42);
        var callerTask = (Task<int>)flight.WrapForCaller(typeof(int), CancellationToken.None, () => { });
        var result = await callerTask;

        //then
        Assert.That(result, Is.EqualTo(42));
    }

    [Test]
    public async Task AttachResult_Should_Complete_NonGeneric_Task_For_Callers()
    {
        //given
        using var flight = new AsyncFlight();

        //when
        flight.AttachResult(null, null);
        var callerTask = flight.WrapForCaller(null, CancellationToken.None, () => { });
        await callerTask;

        //then
        Assert.That(callerTask.IsCompletedSuccessfully, Is.True);
    }

    [Test]
    public async Task FailBeforeAttach_Should_Propagate_The_Original_Exception()
    {
        //given
        using var flight = new AsyncFlight();
        var originalException = new InvalidOperationException("flight failure");
        var callerTask = (Task<int>)flight.WrapForCaller(typeof(int), CancellationToken.None, () => { });

        //when
        flight.FailBeforeAttach(originalException);
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(async () => await callerTask);

        //then
        Assert.That(ReferenceEquals(exception, originalException), Is.True);
    }

    [Test]
    public async Task WrapForCaller_Should_Cancel_Each_Caller_And_Flight_When_All_Cancel()
    {
        //given
        using var flight = new AsyncFlight();
        using var leaderCancellation = new CancellationTokenSource();
        using var firstFollowerCancellation = new CancellationTokenSource();
        using var secondFollowerCancellation = new CancellationTokenSource();
        
        Assert.That(flight.TryJoin(), Is.True);
        Assert.That(flight.TryJoin(), Is.True);
        
        var executionToken = flight.ExecutionToken;
        var allCanceledCalls = 0;
        Action onAllCanceled = () => Interlocked.Increment(ref allCanceledCalls);
        var leaderTask = (Task<int>)flight.WrapForCaller(typeof(int), leaderCancellation.Token, onAllCanceled);
        var firstFollowerTask = (Task<int>)flight.WrapForCaller(typeof(int), firstFollowerCancellation.Token, onAllCanceled);
        var secondFollowerTask = (Task<int>)flight.WrapForCaller(typeof(int), secondFollowerCancellation.Token, onAllCanceled);

        //when
        await leaderCancellation.CancelAsync();
        await firstFollowerCancellation.CancelAsync();

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(executionToken.IsCancellationRequested, Is.False);
            Assert.That(allCanceledCalls, Is.Zero);
        }

        await secondFollowerCancellation.CancelAsync();
        var canceledCallerTasks = new[] { leaderTask, firstFollowerTask, secondFollowerTask };
        var callerTokens = new[]
        {
            leaderCancellation.Token,
            firstFollowerCancellation.Token,
            secondFollowerCancellation.Token
        };
        for (var index = 0; index < canceledCallerTasks.Length; index++)
        {
            var exception = await Assert.ThrowsAsync<OperationCanceledException>(
                async () => await canceledCallerTasks[index]);
            
            Assert.That(exception, Is.Not.Null);
            Assert.That(exception!.CancellationToken, Is.EqualTo(callerTokens[index]));
        }

        using (Assert.EnterMultipleScope())
        {
            Assert.That(executionToken.IsCancellationRequested, Is.True);
            Assert.That(allCanceledCalls, Is.EqualTo(1));
        }
    }

    [Test]
    public void TryJoin_Should_Reject_Callers_After_Flight_Completes()
    {
        //given
        using var flight = new AsyncFlight();

        //when
        flight.MarkCompleted();

        //then
        Assert.That(flight.TryJoin(), Is.False);
    }
}
