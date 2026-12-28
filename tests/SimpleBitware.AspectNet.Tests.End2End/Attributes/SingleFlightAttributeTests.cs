using System.Diagnostics;
using SimpleBitware.AspectNet.Tests.Library.TestClasses;

namespace SimpleBitware.AspectNet.Tests.End2End.Attributes;

/// <summary>
/// Tests single-flight behavior of woven synchronous and asynchronous methods.
/// </summary>
public class SingleFlightAttributeTests
{
    [Test]
    public void Should_Share_Result_When_Synchronous_Method_Is_Invoked_Concurrently()
    {
        //given
        const int callerCount = 3;
        using var singleFlightSyncTestClass = new SingleFlightSyncTestClass(blockExecution: true);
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
            .Select(index => new Thread((state) =>
            {
                var testClass = (SingleFlightSyncTestClass)state!;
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
            thread.Start(singleFlightSyncTestClass);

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
                Assert.That(singleFlightSyncTestClass.WaitForExecution(waitTimeout), Is.True, "The leader did not enter the method.");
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
            singleFlightSyncTestClass.ReleaseExecution();
            joinedThreads = threads.Select(thread => thread.Join(waitTimeout)).ToArray();
        }

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(joinedThreads, Has.All.True);
            Assert.That(errors, Has.All.Null);
            Assert.That(results, Is.EqualTo(Enumerable.Repeat<int?>(1, callerCount)));
            Assert.That(singleFlightSyncTestClass.ExecutionCount, Is.EqualTo(1));
        }
    }

    [Test]
    public async Task Should_Share_Result_When_Asynchronous_Method_Is_Invoked_Concurrently()
    {
        //given
        const int callerCount = 3;
        using var singleFlightAsyncTestClass = new SingleFlightAsyncTestClass(blockExecution: true);
        var operationId = Guid.NewGuid();
        var waitTimeout = Debugger.IsAttached ? Timeout.InfiniteTimeSpan : TimeSpan.FromSeconds(5);
        var start = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var ready = Enumerable.Range(0, callerCount)
            .Select(_ => new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously))
            .ToArray();
        var callsReturned = Enumerable.Range(0, callerCount)
            .Select(_ => new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously))
            .ToArray();
        var results = new Task<int>?[callerCount];
        var errors = new Exception?[callerCount];
        var threads = Enumerable.Range(0, callerCount)
            .Select(index => new Thread(state =>
            {
                var testClass = (SingleFlightAsyncTestClass)state!;
                ready[index].TrySetResult(true);
                start.Task.GetAwaiter().GetResult();

                try
                {
                    results[index] = testClass.ExecuteAsync(operationId);
                }
                catch (Exception exception)
                {
                    errors[index] = exception;
                }
                finally
                {
                    callsReturned[index].TrySetResult(true);
                }
            }))
            .ToArray();

        foreach (var thread in threads)
            thread.Start(singleFlightAsyncTestClass);

        bool[] joinedThreads;
        try
        {
            Assert.That(
                Task.WhenAll(ready.Select(signal => signal.Task)).Wait(waitTimeout),
                Is.True,
                "Callers did not become ready.");
            //when
            start.TrySetResult(true);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(
                    Task.WhenAll(callsReturned.Select(signal => signal.Task)).Wait(waitTimeout),
                    Is.True,
                    "Callers did not return from invoking the method.");
                Assert.That(singleFlightAsyncTestClass.WaitForExecution(waitTimeout), Is.True, "The leader did not enter the method.");
            }
        }
        finally
        {
            start.TrySetResult(true);
            singleFlightAsyncTestClass.ReleaseExecution();
            joinedThreads = threads.Select(thread => thread.Join(waitTimeout)).ToArray();
        }

        var completedResults = await Task.WhenAll(results.Where(result => result != null).Select(result => result!)).WaitAsync(waitTimeout);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(joinedThreads, Has.All.True);
            Assert.That(errors, Has.All.Null);
            Assert.That(results, Has.All.Not.Null);
            Assert.That(completedResults, Is.EqualTo(Enumerable.Repeat(1, callerCount)));
            Assert.That(singleFlightAsyncTestClass.ExecutionCount, Is.EqualTo(1));
        }
    }
}
