using SimpleBitware.AspectNet.Attributes;

namespace SimpleBitware.AspectNet.Tests.Unit.Attributes.SingleFlight;

public partial class SingleFlightAttributeTests
{
    [Test]
    public void OnEntry_Should_Not_Skip_Leader_Execution_When_Synchronous_Call()
    {
        //given
        var attribute = new SingleFlightAttribute();
        var context = SingleFlightTestContextFactory.Create(typeof(int));

        //when
        attribute.OnEntry(context);
        context.ReturnValue = 17;
        attribute.OnSuccess(context);
        attribute.OnExit(context);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(context.SkipMethodExecution, Is.False);
            Assert.That(context.ReturnValue, Is.EqualTo(17));
            Assert.That(context.Data, Is.Not.Null);
        }
    }

    [Test]
    public void OnEntry_Should_Share_Leader_Result_When_Synchronous_Calls_Are_Concurrent()
    {
        //given
        var attribute = new SingleFlightAttribute();
        var memberName = Guid.NewGuid().ToString("N");
        var leaderContext = SingleFlightTestContextFactory.Create(typeof(int), memberName);
        var followerContext = SingleFlightTestContextFactory.Create(typeof(int), memberName);
        attribute.OnEntry(leaderContext);

        using var followerStarted = new ManualResetEventSlim();
        using var followerFinished = new ManualResetEventSlim();
        Exception? followerException = null;
        var followerThread = new Thread((state) =>
        {
            var (started, finished) = ((ManualResetEventSlim Started, ManualResetEventSlim Finished))state!;
            started.Set();
            try
            {
                attribute.OnEntry(followerContext);
            }
#pragma warning disable CA1031
            catch (Exception exception)
#pragma warning restore CA1031
            {
                followerException = exception;
            }
            finally
            {
                finished.Set();
            }
        });

        followerThread.Start((followerStarted, followerFinished));
        try
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(followerStarted.Wait(TimeSpan.FromSeconds(5)), Is.True);
                Assert.That(
                    SpinWait.SpinUntil(
                        () => (followerThread.ThreadState & System.Threading.ThreadState.WaitSleepJoin) != 0,
                        TimeSpan.FromSeconds(5)),
                    Is.True,
                    "The follower did not wait for the in-flight call.");
            }

            //when
            leaderContext.ReturnValue = 23;
            attribute.OnSuccess(leaderContext);
            
            Assert.That(followerFinished.Wait(TimeSpan.FromSeconds(5)), Is.True);
            
            attribute.OnSuccess(followerContext);
            attribute.OnExit(leaderContext);
            attribute.OnExit(followerContext);

            //then
            using (Assert.EnterMultipleScope())
            {
                Assert.That(followerException, Is.Null);
                Assert.That(leaderContext.SkipMethodExecution, Is.False);
                Assert.That(followerContext.SkipMethodExecution, Is.True);
                Assert.That(followerContext.ReturnValue, Is.EqualTo(23));
            }
        }
        finally
        {
            if (!followerFinished.IsSet)
            {
                leaderContext.ReturnValue = 23;
                attribute.OnSuccess(leaderContext);
            }

            Assert.That(followerThread.Join(TimeSpan.FromSeconds(5)), Is.True);
        }
    }

    [Test]
    public void OnException_Should_Propagate_Leader_Exception_When_Synchronous_Calls_Are_Concurrent()
    {
        //given
        var attribute = new SingleFlightAttribute();
        var memberName = Guid.NewGuid().ToString("N");
        var leaderContext = SingleFlightTestContextFactory.Create(typeof(int), memberName);
        var followerContext = SingleFlightTestContextFactory.Create(typeof(int), memberName);
        var originalException = new InvalidOperationException("leader failure");
        attribute.OnEntry(leaderContext);

        Exception? followerException = null;
        using var followerStarted = new ManualResetEventSlim();
        using var followerFinished = new ManualResetEventSlim();
        var followerThread = new Thread((state) =>
        {
            var (started, finished) = ((ManualResetEventSlim Started, ManualResetEventSlim Finished))state!;
            started.Set();
            try
            {
                attribute.OnEntry(followerContext);
            }
#pragma warning disable CA1031
            catch (Exception exception)
#pragma warning restore CA1031
            {
                followerException = exception;
            }
            finally
            {
                finished.Set();
            }
        });

        followerThread.Start((followerStarted, followerFinished));
        try
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(followerStarted.Wait(TimeSpan.FromSeconds(5)), Is.True);
                Assert.That(
                    SpinWait.SpinUntil(
                        () => (followerThread.ThreadState & System.Threading.ThreadState.WaitSleepJoin) != 0,
                        TimeSpan.FromSeconds(5)),
                    Is.True,
                    "The follower did not wait for the in-flight call.");
            }

            //when
            leaderContext.Exception = originalException;
            attribute.OnException(leaderContext);
            Assert.That(followerFinished.Wait(TimeSpan.FromSeconds(5)), Is.True);
            attribute.OnExit(leaderContext);
            attribute.OnExit(followerContext);

            //then
            using (Assert.EnterMultipleScope())
            {
                Assert.That(ReferenceEquals(followerException, originalException), Is.True);
                Assert.That(followerContext.SkipMethodExecution, Is.True);
            }
        }
        finally
        {
            if (!followerFinished.IsSet)
            {
                leaderContext.Exception = originalException;
                attribute.OnException(leaderContext);
            }

            Assert.That(followerThread.Join(TimeSpan.FromSeconds(5)), Is.True);
        }
    }
}
