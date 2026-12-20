using SimpleBitware.AspectNet.Attributes.SingleFlight;

namespace SimpleBitware.AspectNet.Tests.Unit.Attributes.SingleFlight;

public class SyncFlightHandlerTests
{
    [Test]
    public void OnEntry_Should_Share_Leader_Result_With_Follower()
    {
        //given
        var key = Guid.NewGuid().ToString("N");
        var leaderHandler = new SyncFlightHandler(key, CancellationToken.None);
        var followerHandler = new SyncFlightHandler(key, CancellationToken.None);
        var leaderContext = SingleFlightTestContextFactory.Create(typeof(int));
        var followerContext = SingleFlightTestContextFactory.Create(typeof(int));
        leaderHandler.OnEntry(leaderContext);

        using var followerStarted = new ManualResetEventSlim();
        using var followerFinished = new ManualResetEventSlim();
        Exception? followerException = null;
        var followerThread = new Thread((state) =>
        {
            var (started, finished) = ((ManualResetEventSlim, ManualResetEventSlim))state!;
            started.Set();
            try
            {
                followerHandler.OnEntry(followerContext);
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
            leaderContext.ReturnValue = 31;
            leaderHandler.OnSuccess(leaderContext);
            
            Assert.That(followerFinished.Wait(TimeSpan.FromSeconds(5)), Is.True);
            
            followerHandler.OnSuccess(followerContext);
            leaderHandler.OnExit(leaderContext);
            followerHandler.OnExit(followerContext);

            //then
            using (Assert.EnterMultipleScope())
            {
                Assert.That(followerException, Is.Null);
                Assert.That(followerContext.SkipMethodExecution, Is.True);
                Assert.That(followerContext.ReturnValue, Is.EqualTo(31));
            }
        }
        finally
        {
            if (!followerFinished.IsSet)
            {
                leaderContext.ReturnValue = 31;
                leaderHandler.OnSuccess(leaderContext);
            }

            Assert.That(followerThread.Join(TimeSpan.FromSeconds(5)), Is.True);
        }
    }

    [Test]
    public void OnException_Should_Propagate_Leader_Exception_To_Follower()
    {
        //given
        var key = Guid.NewGuid().ToString("N");
        var leaderHandler = new SyncFlightHandler(key, CancellationToken.None);
        var followerHandler = new SyncFlightHandler(key, CancellationToken.None);
        var leaderContext = SingleFlightTestContextFactory.Create(typeof(int));
        var followerContext = SingleFlightTestContextFactory.Create(typeof(int));
        var originalException = new InvalidOperationException("leader failure");
        leaderHandler.OnEntry(leaderContext);

        Exception? followerException = null;
        using var followerStarted = new ManualResetEventSlim();
        using var followerFinished = new ManualResetEventSlim();
        var followerThread = new Thread((state) =>
        {
            var (started, finished) = ((ManualResetEventSlim, ManualResetEventSlim))state!;
            started.Set();
            try
            {
                followerHandler.OnEntry(followerContext);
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
            leaderHandler.OnException(leaderContext);

            //then
            using (Assert.EnterMultipleScope())
            {
                Assert.That(followerFinished.Wait(TimeSpan.FromSeconds(5)), Is.True);
                Assert.That(ReferenceEquals(followerException, originalException), Is.True);
                Assert.That(followerContext.SkipMethodExecution, Is.True);
            }
        }
        finally
        {
            if (!followerFinished.IsSet)
            {
                leaderContext.Exception = originalException;
                leaderHandler.OnException(leaderContext);
            }

            Assert.That(followerThread.Join(TimeSpan.FromSeconds(5)), Is.True);
        }
    }

    [Test]
    public void OnExit_Should_Fail_Follower_When_Leader_Has_No_Outcome()
    {
        //given
        var key = Guid.NewGuid().ToString("N");
        var leaderHandler = new SyncFlightHandler(key, CancellationToken.None);
        var followerHandler = new SyncFlightHandler(key, CancellationToken.None);
        var leaderContext = SingleFlightTestContextFactory.Create(typeof(int));
        var followerContext = SingleFlightTestContextFactory.Create(typeof(int));
        leaderHandler.OnEntry(leaderContext);

        Exception? followerException = null;
        using var followerStarted = new ManualResetEventSlim();
        using var followerFinished = new ManualResetEventSlim();
        var followerThread = new Thread((state) =>
        {
            var (started, finished) = ((ManualResetEventSlim, ManualResetEventSlim))state!;
            started.Set();
            try
            {
                followerHandler.OnEntry(followerContext);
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
            leaderHandler.OnExit(leaderContext);
            Assert.That(followerFinished.Wait(TimeSpan.FromSeconds(5)), Is.True);

            //then
            using (Assert.EnterMultipleScope())
            {
                Assert.That(followerException, Is.TypeOf<InvalidOperationException>());
                Assert.That(followerException!.Message, Does.Contain(key));
            }
        }
        finally
        {
            if (!followerFinished.IsSet)
                leaderHandler.OnExit(leaderContext);

            Assert.That(followerThread.Join(TimeSpan.FromSeconds(5)), Is.True);
        }
    }

    [Test]
    public void OnEntry_Should_Throw_When_Follower_Cancellation_Is_Requested()
    {
        //given
        var key = Guid.NewGuid().ToString("N");
        var leaderHandler = new SyncFlightHandler(key, CancellationToken.None);
        using var cancellation = new CancellationTokenSource();
        var followerHandler = new SyncFlightHandler(key, cancellation.Token);
        var leaderContext = SingleFlightTestContextFactory.Create(typeof(int));
        var followerContext = SingleFlightTestContextFactory.Create(typeof(int));
        leaderHandler.OnEntry(leaderContext);

        using var followerReady = new ManualResetEventSlim();
        Exception? followerException = null;
        var followerThread = new Thread((state) =>
        {
            var follower = (ManualResetEventSlim)state!;
            follower.Set();
            try
            {
                followerHandler.OnEntry(followerContext);
            }
#pragma warning disable CA1031
            catch (Exception exception)
#pragma warning restore CA1031
            {
                followerException = exception;
            }
        });

        followerThread.Start(followerReady);
        try
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(followerReady.Wait(TimeSpan.FromSeconds(5)), Is.True);
                Assert.That(
                    SpinWait.SpinUntil(
                        () => (followerThread.ThreadState & System.Threading.ThreadState.WaitSleepJoin) != 0,
                        TimeSpan.FromSeconds(5)),
                    Is.True,
                    "The follower did not wait for the in-flight call.");
            }

            //when
            cancellation.Cancel();

            //then
            using (Assert.EnterMultipleScope())
            {
                Assert.That(followerThread.Join(TimeSpan.FromSeconds(5)), Is.True);
                Assert.That(followerException, Is.TypeOf<OperationCanceledException>());
            }
        }
        finally
        {
            leaderContext.ReturnValue = 31;
            leaderHandler.OnSuccess(leaderContext);
            if (followerThread.IsAlive)
                Assert.That(followerThread.Join(TimeSpan.FromSeconds(5)), Is.True);
        }
    }
}
