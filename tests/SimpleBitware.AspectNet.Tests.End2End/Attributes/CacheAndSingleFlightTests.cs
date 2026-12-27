using System.Diagnostics;
using SimpleBitware.AspectNet.Tests.Library.TestClasses;

namespace SimpleBitware.AspectNet.Tests.End2End.Attributes;

public class CacheAndSingleFlightTests
{
    [Test]
    public void Should_Cache_Result_When_Combined_With_SingleFlight()
    {
        //given
        using var cacheSingleFlightTestClass = new CacheSingleFlightTestClass();
        var operationId = Guid.NewGuid();

        //when
        var firstResult = cacheSingleFlightTestClass.Execute(operationId);
        var cachedResult = cacheSingleFlightTestClass.Execute(operationId);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(firstResult, Is.EqualTo(1));
            Assert.That(cachedResult, Is.EqualTo(1));
            Assert.That(cacheSingleFlightTestClass.ExecutionCount, Is.EqualTo(1));
        }
    }

    [Test]
    public async Task ExecuteAsync_Should_Cache_Result_When_Combined_With_SingleFlight()
    {
        //given
        var cancellationToken = CancellationToken.None;
        using var cacheSingleFlightTestClass = new CacheSingleFlightTestClass();
        var operationId = Guid.NewGuid();

        //when
        var firstResult = await cacheSingleFlightTestClass.ExecuteAsync(operationId, cancellationToken);
        var cachedResult = await cacheSingleFlightTestClass.ExecuteAsync(operationId, cancellationToken);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(firstResult, Is.EqualTo(1));
            Assert.That(cachedResult, Is.EqualTo(1));
            Assert.That(cacheSingleFlightTestClass.ExecutionCount, Is.EqualTo(1));
        }
    }

    [Test]
    public async Task ExecuteAsync_Should_Share_Result_When_Concurrent_Callers_Use_The_Same_Key()
    {
        //given
        var cancellationToken = CancellationToken.None;
        using var cacheSingleFlightTestClass = new CacheSingleFlightTestClass(blockExecution: true);
        var operationId = Guid.NewGuid();
        var otherOperationId = Guid.NewGuid();
        var waitTimeout = Debugger.IsAttached ? Timeout.InfiniteTimeSpan : TimeSpan.FromSeconds(5);

        //when
        var first = cacheSingleFlightTestClass.ExecuteAsync(operationId, cancellationToken);
        var second = cacheSingleFlightTestClass.ExecuteAsync(operationId, cancellationToken);
        var third = cacheSingleFlightTestClass.ExecuteAsync(operationId, cancellationToken);
        var other = cacheSingleFlightTestClass.ExecuteAsync(otherOperationId, cancellationToken);
        try
        {
            //then
            using (Assert.EnterMultipleScope())
            {
                Assert.That(first.IsCompleted, Is.False);
                Assert.That(second.IsCompleted, Is.False);
                Assert.That(third.IsCompleted, Is.False);
                Assert.That(other.IsCompleted, Is.False);
                Assert.That(cacheSingleFlightTestClass.ExecutionCount, Is.EqualTo(2));
            }
        }
        finally
        {
            cacheSingleFlightTestClass.ReleaseExecution();
        }

        var results = await Task.WhenAll(first, second, third, other).WaitAsync(waitTimeout, cancellationToken);
        var cachedResult = await cacheSingleFlightTestClass.ExecuteAsync(operationId, cancellationToken).WaitAsync(waitTimeout, cancellationToken);
        var otherCachedResult = await cacheSingleFlightTestClass.ExecuteAsync(otherOperationId, cancellationToken).WaitAsync(waitTimeout, cancellationToken);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(results, Is.EqualTo(new[] { 1, 1, 1, 2 }));
            Assert.That(cachedResult, Is.EqualTo(1));
            Assert.That(otherCachedResult, Is.EqualTo(2));
            Assert.That(cacheSingleFlightTestClass.ExecutionCount, Is.EqualTo(2));
        }
    }

    [Test]
    public void Should_Share_Result_When_Three_Concurrent_Callers_Use_Cache_And_SingleFlight()
    {
        //given
        const int callerCount = 3;
        using var cacheSingleFlightTestClass = new CacheSingleFlightTestClass(blockExecution: true);
        var operationId = Guid.NewGuid();
        var waitTimeout = Debugger.IsAttached ? Timeout.InfiniteTimeSpan : TimeSpan.FromSeconds(5);
        var start = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var ready = Enumerable.Range(0, callerCount)
            .Select(_ => new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously))
            .ToArray();
        var callsStarted = Enumerable.Range(0, callerCount)
            .Select(_ => new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously))
            .ToArray();
        var results = new int?[callerCount];
        var errors = new Exception?[callerCount];
        var threads = Enumerable.Range(0, callerCount)
            .Select(index => new Thread(state =>
            {
                var testClass = (CacheSingleFlightTestClass)state!;
                ready[index].TrySetResult(true);
                start.Task.GetAwaiter().GetResult();
                callsStarted[index].TrySetResult(true);

                try
                {
                    results[index] = testClass.Execute(operationId);
                }
                catch (Exception exception)
                {
                    errors[index] = exception;
                }
            }))
            .ToArray();

        foreach (var thread in threads)
            thread.Start(cacheSingleFlightTestClass);

        bool[] joinedThreads;
        try
        {
            Assert.That(
                Task.WhenAll(ready.Select(signal => signal.Task)).Wait(waitTimeout),
                Is.True,
                "Callers did not become ready.");
            start.TrySetResult(true);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(
                    Task.WhenAll(callsStarted.Select(signal => signal.Task)).Wait(waitTimeout),
                    Is.True,
                    "Callers did not start invoking the method.");
                Assert.That(cacheSingleFlightTestClass.WaitForExecution(waitTimeout), Is.True, "The leader did not enter the method.");
                Assert.That(
                    SpinWait.SpinUntil(
                        () => threads.All(thread => (thread.ThreadState & System.Threading.ThreadState.WaitSleepJoin) != 0),
                        waitTimeout),
                    Is.True,
                    "Not all callers reached the in-flight method.");
            }
        }
        finally
        {
            start.TrySetResult(true);
            cacheSingleFlightTestClass.ReleaseExecution();
            joinedThreads = threads.Select(thread => thread.Join(waitTimeout)).ToArray();
        }

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(joinedThreads, Has.All.True);
            Assert.That(errors, Has.All.Null);
            Assert.That(results, Is.EqualTo(Enumerable.Repeat<int?>(1, callerCount)));
            Assert.That(cacheSingleFlightTestClass.ExecutionCount, Is.EqualTo(1));
        }
    }

    [Test]
    public void Should_Expire_Cache_When_Combined_With_SingleFlight()
    {
        //given
        using var cacheSingleFlightTestClass = new CacheSingleFlightTestClass();

        //when
        var firstResult = cacheSingleFlightTestClass.ExecuteWithExpiration();
        var cachedResult = cacheSingleFlightTestClass.ExecuteWithExpiration();
        Thread.Sleep(TimeSpan.FromMilliseconds(350));
        var refreshedResult = cacheSingleFlightTestClass.ExecuteWithExpiration();

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(firstResult, Is.EqualTo(1));
            Assert.That(cachedResult, Is.EqualTo(1));
            Assert.That(refreshedResult, Is.EqualTo(2));
            Assert.That(cacheSingleFlightTestClass.ExpiringMethodExecutionCount, Is.EqualTo(2));
        }
    }

    [Test]
    public void Should_Enforce_Cache_Limit_When_Combined_With_SingleFlight()
    {
        //given
        using var cacheSingleFlightTestClass = new CacheSingleFlightTestClass();

        //when
        var firstResult = cacheSingleFlightTestClass.ExecuteWithSizeLimit(1);
        var cachedFirstResult = cacheSingleFlightTestClass.ExecuteWithSizeLimit(1);
        var secondResult = cacheSingleFlightTestClass.ExecuteWithSizeLimit(2);
        cacheSingleFlightTestClass.ExecuteWithSizeLimit(1);
        cacheSingleFlightTestClass.ExecuteWithSizeLimit(2);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(firstResult, Is.EqualTo(2));
            Assert.That(cachedFirstResult, Is.EqualTo(2));
            Assert.That(secondResult, Is.EqualTo(4));
            Assert.That(cacheSingleFlightTestClass.SizeLimitedMethodExecutionCount, Is.EqualTo(4));
        }
    }
}
