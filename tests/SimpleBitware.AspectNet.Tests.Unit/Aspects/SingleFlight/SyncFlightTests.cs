using SimpleBitware.AspectNet.Aspects.SingleFlight.Runtime;

namespace SimpleBitware.AspectNet.Tests.Unit.Aspects.SingleFlight;

public class SyncFlightTests
{
    [Test]
    public void CompleteWithValue_Should_Return_The_Completed_Value()
    {
        //given
        var flight = new SyncFlight();

        //when
        flight.CompleteWithValue(21);
        var outcome = flight.WaitForOutcome(CancellationToken.None);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(outcome.Value, Is.EqualTo(21));
            Assert.That(outcome.IsFaulted, Is.False);
            Assert.That(outcome.Exception, Is.Null);
        }
    }

    [Test]
    public void CompleteWithException_Should_Return_The_Original_Exception()
    {
        //given
        var flight = new SyncFlight();
        var originalException = new InvalidOperationException("flight failure");

        //when
        flight.CompleteWithException(originalException);
        var outcome = flight.WaitForOutcome(CancellationToken.None);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(outcome.IsFaulted, Is.True);
            Assert.That(ReferenceEquals(outcome.Exception, originalException), Is.True);
        }
    }

    [Test]
    public void Complete_Should_Keep_The_First_Outcome()
    {
        //given
        var flight = new SyncFlight();
        var originalException = new InvalidOperationException("first outcome");

        //when
        flight.CompleteWithException(originalException);
        flight.CompleteWithValue(21);
        var outcome = flight.WaitForOutcome(CancellationToken.None);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(outcome.IsFaulted, Is.True);
            Assert.That(ReferenceEquals(outcome.Exception, originalException), Is.True);
        }
    }

    [Test]
    public void WaitForOutcome_Should_Throw_When_Waiter_Is_Canceled()
    {
        //given
        var flight = new SyncFlight();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var token = cancellation.Token;

        //when
        Assert.Throws<OperationCanceledException>(() => flight.WaitForOutcome(token));
    }
}
