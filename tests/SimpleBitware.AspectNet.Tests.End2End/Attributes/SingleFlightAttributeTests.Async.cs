using System.Diagnostics;
using SimpleBitware.AspectNet.Tests.Library.TestClasses;

namespace SimpleBitware.AspectNet.Tests.End2End.Attributes;

public partial class SingleFlightAttributeTests
{
    [Test]
    public async Task Should_Execute_Asynchronous_Method_Once()
    {
        //given
        using var singleFlightAsyncTestClass = new SingleFlightAsyncTestClass();
        var operationId = Guid.NewGuid();

        //when
        var result = await singleFlightAsyncTestClass.ExecuteAsync(operationId);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result, Is.EqualTo(1));
            Assert.That(singleFlightAsyncTestClass.ExecutionCount, Is.EqualTo(1));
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
#pragma warning disable CA1031
                catch (Exception exception)
#pragma warning restore CA1031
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

        var completedResults = await Task.WhenAll(results.Where(result => result != null).Select(result => result!));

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
