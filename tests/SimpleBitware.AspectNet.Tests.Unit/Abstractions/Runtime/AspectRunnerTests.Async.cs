using System.Threading.Tasks.Sources;
using SimpleBitware.AspectNet.Abstractions.Runtime;

namespace SimpleBitware.AspectNet.Tests.Unit.Abstractions.Runtime;

public partial class AspectRunnerTests
{
    [TestCase(ExecutionKind.Task, true, false)]
    [TestCase(ExecutionKind.Task, true, true)]
    [TestCase(ExecutionKind.ValueTask, true, false)]
    [TestCase(ExecutionKind.ValueTask, true, true)]
    [TestCase(ExecutionKind.ValueTask, false, false)]
    [TestCase(ExecutionKind.ValueTask, false, true)]
    public async Task Execute_Should_Resolve_Async_Return_Value_Before_Outer_Success_When_Inner_Aspect_Sets_It(
        ExecutionKind kind, bool useTask, bool suppressException)
    {
        //given
        var context = CreateContext();
        var completion = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        object? observedByOuter = null;
        var outer = new RecordingAspect
        {
            SuccessHandler = (_, invocation) => observedByOuter = invocation.ReturnValue
        };
        var inner = new RecordingAspect
        {
            SuccessHandler = (_, invocation) => invocation.ReturnValue = useTask
                ? completion.Task
                : new ValueTask<int>(completion.Task),
            ExceptionHandler = (_, invocation) =>
            {
                invocation.Exception = null;
                invocation.ReturnValue = useTask ? completion.Task : new ValueTask<int>(completion.Task);
            }
        };

        //when
        var execution = ExecuteResult(kind, context, [outer, inner], _ =>
            suppressException ? throw new InvalidOperationException("body failed") : 10);
        Assert.That(execution.IsCompleted, Is.False);
        completion.SetResult(42);
        var result = await execution;

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result, Is.EqualTo(42));
            Assert.That(observedByOuter, Is.EqualTo(42));
            Assert.That(context.ReturnValue, Is.EqualTo(42));
            Assert.That(context.Exception, Is.Null);
            Assert.That(inner.Calls, Is.EqualTo(suppressException
                ? EntryExceptionExit
                : EntrySuccessExit));
            Assert.That(outer.Calls, Is.EqualTo(EntrySuccessExit));
        }
    }

    [TestCase(ExecutionKind.Task, true, false)]
    [TestCase(ExecutionKind.Task, true, true)]
    [TestCase(ExecutionKind.ValueTask, true, false)]
    [TestCase(ExecutionKind.ValueTask, true, true)]
    [TestCase(ExecutionKind.ValueTask, false, false)]
    [TestCase(ExecutionKind.ValueTask, false, true)]
    public async Task Execute_Should_Notify_Outer_Aspect_When_Skipped_Async_Return_Value_Faults(
        ExecutionKind kind, bool useTask, bool returnsResult)
    {
        //given
        var context = CreateContext();
        var completion = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var failure = new InvalidOperationException("skipped return failed");
        Exception? observedByOuter = null;
        var outer = new RecordingAspect
        {
            ExceptionHandler = (_, invocation) => observedByOuter = invocation.Exception
        };
        var inner = new RecordingAspect
        {
            EntryHandler = (_, invocation) =>
            {
                invocation.SkipMethodExecution = true;
                invocation.ReturnValue = useTask
                    ? completion.Task
                    : returnsResult ? new ValueTask<int>(completion.Task) : new ValueTask(completion.Task);
            }
        };

        //when
        var execution = returnsResult
            ? ExecuteResult(kind, context, [outer, inner], _ => throw new AssertionException("Body must not run."))
            : ExecuteVoid(kind, context, [outer, inner], _ => throw new AssertionException("Body must not run."));
        Assert.That(execution.IsCompleted, Is.False);
        completion.SetException(failure);
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(async () => await execution);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(exception, Is.SameAs(failure));
            Assert.That(observedByOuter, Is.SameAs(failure));
            Assert.That(context.Exception, Is.SameAs(failure));
            Assert.That(inner.Calls, Is.EqualTo(EntryExit));
            Assert.That(outer.Calls, Is.EqualTo(EntryExceptionExit));
        }
    }

    [TestCase(ExecutionKind.Task, true, false)]
    [TestCase(ExecutionKind.Task, true, true)]
    [TestCase(ExecutionKind.ValueTask, true, false)]
    [TestCase(ExecutionKind.ValueTask, true, true)]
    [TestCase(ExecutionKind.ValueTask, false, false)]
    [TestCase(ExecutionKind.ValueTask, false, true)]
    public async Task Execute_Should_Handle_Faulted_Async_Return_Value_At_Correct_Aspect_Boundary(
        ExecutionKind kind, bool useTask, bool duringSuppression)
    {
        //given
        var context = CreateContext();
        var completion = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var failure = new ArgumentException("return value failed");
        Exception? observedByHandler = null;
        var outer = new RecordingAspect
        {
            ExceptionHandler = (_, invocation) =>
            {
                observedByHandler = invocation.Exception;
                invocation.Exception = null;
                invocation.ReturnValue = 77;
            }
        };
        var inner = new RecordingAspect
        {
            SuccessHandler = (_, invocation) => invocation.ReturnValue = useTask
                ? completion.Task
                : new ValueTask<int>(completion.Task),
            ExceptionHandler = (_, invocation) =>
            {
                if (!duringSuppression)
                    observedByHandler = invocation.Exception;
                invocation.Exception = null;
                invocation.ReturnValue = duringSuppression
                    ? useTask ? completion.Task : new ValueTask<int>(completion.Task)
                    : 42;
            }
        };

        //when
        var execution = ExecuteResult(kind, context, [outer, inner], _ =>
            duringSuppression ? throw new InvalidOperationException("body failed") : 10);
        Assert.That(execution.IsCompleted, Is.False);
        completion.SetException(failure);
        var result = await execution;

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result, Is.EqualTo(duringSuppression ? 77 : 42));
            Assert.That(observedByHandler, Is.SameAs(failure));
            Assert.That(context.Exception, Is.Null);
            Assert.That(inner.Calls, Is.EqualTo(duringSuppression
                ? EntryExceptionExit
                : EntrySuccessExceptionExit));
            Assert.That(outer.Calls, Is.EqualTo(duringSuppression
                ? EntryExceptionExit
                : EntrySuccessExit));
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task ExecuteValueTaskAsync_Should_Consume_Skipped_ValueTask_Once_When_Aspects_Are_Nested(bool returnsResult)
    {
        //given
        var context = CreateContext();
        var source = new SingleConsumptionValueTaskSource();
        object? observedByInner = null;
        var outer = new RecordingAspect();
        var inner = new RecordingAspect
        {
            EntryHandler = (_, invocation) =>
            {
                invocation.SkipMethodExecution = true;
                invocation.ReturnValue = returnsResult ? source.ResultTask : source.Task;
            },
            SuccessHandler = (_, invocation) => observedByInner = invocation.ReturnValue
        };

        //when
        var execution = returnsResult
            ? ExecuteResult(ExecutionKind.ValueTask, context, [outer, inner], _ => throw new AssertionException("Body must not run."))
            : ExecuteVoid(ExecutionKind.ValueTask, context, [outer, inner], _ => throw new AssertionException("Body must not run."));
        Assert.That(execution.IsCompleted, Is.False);
        source.SetResult(42);
        await execution;

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(source.ConsumptionCount, Is.EqualTo(1));
            Assert.That(inner.Calls, Is.EqualTo(EntrySuccessExit));
            Assert.That(outer.Calls, Is.EqualTo(EntrySuccessExit));
            if (returnsResult)
            {
                Assert.That(((Task<int>)execution).Result, Is.EqualTo(42));
                Assert.That(observedByInner, Is.EqualTo(42));
                Assert.That(context.ReturnValue, Is.EqualTo(42));
            }
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task ExecuteValueTaskAsync_Should_Consume_Aspect_Return_Value_Once_When_Aspects_Are_Nested(bool suppressException)
    {
        //given
        var context = CreateContext();
        var source = new SingleConsumptionValueTaskSource();
        var outer = new RecordingAspect();
        var inner = new RecordingAspect
        {
            SuccessHandler = (_, invocation) => invocation.ReturnValue = source.ResultTask,
            ExceptionHandler = (_, invocation) =>
            {
                invocation.Exception = null;
                invocation.ReturnValue = source.ResultTask;
            }
        };

        //when
        var execution = ExecuteResult(ExecutionKind.ValueTask, context, [outer, inner], _ =>
            suppressException ? throw new InvalidOperationException("body failed") : 10);
        Assert.That(execution.IsCompleted, Is.False);
        source.SetResult(42);
        var result = await execution;

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result, Is.EqualTo(42));
            Assert.That(context.ReturnValue, Is.EqualTo(42));
            Assert.That(source.ConsumptionCount, Is.EqualTo(1));
            Assert.That(inner.Calls, Is.EqualTo(suppressException
                ? EntryExceptionExit
                : EntrySuccessExit));
            Assert.That(outer.Calls, Is.EqualTo(EntrySuccessExit));
        }
    }

    private sealed class SingleConsumptionValueTaskSource : IValueTaskSource<int>, IValueTaskSource
    {
        private ManualResetValueTaskSourceCore<int> source = new() { RunContinuationsAsynchronously = true };

        public int ConsumptionCount { get; private set; }
        public ValueTask<int> ResultTask => new(this, source.Version);
        public ValueTask Task => new(this, source.Version);
        public void SetResult(int value) => source.SetResult(value);

        public int GetResult(short token)
        {
            if (++ConsumptionCount != 1)
                throw new InvalidOperationException("ValueTask was consumed more than once.");
            return source.GetResult(token);
        }

        void IValueTaskSource.GetResult(short token) => GetResult(token);
        public ValueTaskSourceStatus GetStatus(short token) => source.GetStatus(token);
        public void OnCompleted(Action<object?> continuation, object? state, short token, ValueTaskSourceOnCompletedFlags flags)
            => source.OnCompleted(continuation, state, token, flags);
    }

    [TestCase(ExecutionKind.Task)]
    [TestCase(ExecutionKind.ValueTask)]
    public Task Execute_Should_Run_Aspects_In_Nesting_Order_When_Body_Returns_A_Result_Asynchronously(ExecutionKind kind)
        => VerifyResultAspectOrder(kind);

    [TestCase(ExecutionKind.Task)]
    [TestCase(ExecutionKind.ValueTask)]
    public Task Execute_Should_Run_Aspects_In_Nesting_Order_When_Body_Returns_No_Result_Asynchronously(ExecutionKind kind)
        => VerifyVoidAspectOrder(kind);

    [TestCase(ExecutionKind.Task)]
    [TestCase(ExecutionKind.ValueTask)]
    public Task Execute_Should_Return_Aspect_Value_When_Execution_Is_Skipped_Asynchronously(ExecutionKind kind)
        => VerifySkippedResult(kind);

    [TestCase(ExecutionKind.Task)]
    [TestCase(ExecutionKind.ValueTask)]
    public Task Execute_Should_Skip_The_Body_When_An_Aspect_Skips_A_Void_Invocation_Asynchronously(ExecutionKind kind)
        => VerifySkippedVoid(kind);

    [TestCase(ExecutionKind.Task)]
    [TestCase(ExecutionKind.ValueTask)]
    public Task Execute_Should_Return_Default_When_Context_Already_Skips_Execution_Asynchronously(ExecutionKind kind)
        => VerifyInitiallySkippedResult(kind);

    [TestCase(ExecutionKind.Task)]
    [TestCase(ExecutionKind.ValueTask)]
    public Task Execute_Should_Propagate_Exception_And_Run_Exit_When_Body_Throws_Asynchronously(ExecutionKind kind)
        => VerifyResultExceptionPropagation(kind);

    [TestCase(ExecutionKind.Task)]
    [TestCase(ExecutionKind.ValueTask)]
    public Task Execute_Should_Return_Replacement_When_Aspect_Suppresses_Exception_Asynchronously(ExecutionKind kind)
        => VerifyResultExceptionSuppression(kind);

    [TestCase(ExecutionKind.Task)]
    [TestCase(ExecutionKind.ValueTask)]
    public Task Execute_Should_Suppress_Exception_When_Aspect_Handles_Void_Invocation_Failure_Asynchronously(ExecutionKind kind)
        => VerifyVoidExceptionSuppression(kind);

    [TestCase(ExecutionKind.Task)]
    [TestCase(ExecutionKind.ValueTask)]
    public Task Execute_Should_Reject_Null_Arguments_When_Invoking_Any_Overload_Asynchronously(ExecutionKind kind)
        => VerifyNullArguments(kind);

    [TestCase(ExecutionKind.Task, false)]
    [TestCase(ExecutionKind.ValueTask, false)]
    [TestCase(ExecutionKind.ValueTask, true)]
    public async Task Execute_Should_Await_Aspect_Task_When_Result_Execution_Is_Skipped(ExecutionKind kind, bool useTask)
    {
        //given
        var context = CreateContext();
        var completion = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var aspect = new RecordingAspect
        {
            EntryHandler = (_, invocation) =>
            {
                invocation.SkipMethodExecution = true;
                invocation.ReturnValue = kind == ExecutionKind.Task || useTask
                    ? completion.Task
                    : new ValueTask<int>(completion.Task);
            }
        };

        //when
        var execution = ExecuteResult(kind, context, [aspect], _ => throw new AssertionException("Body must not run."));
        Assert.That(execution.IsCompleted, Is.False);
        completion.SetResult(42);
        var result = await execution;

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result, Is.EqualTo(42));
            Assert.That(aspect.Calls, Is.EqualTo(EntrySuccessExit));
        }
    }

    [TestCase(ExecutionKind.Task, false)]
    [TestCase(ExecutionKind.ValueTask, false)]
    [TestCase(ExecutionKind.ValueTask, true)]
    public async Task Execute_Should_Await_Aspect_Task_When_Void_Execution_Is_Skipped(ExecutionKind kind, bool useTask)
    {
        //given
        var context = CreateContext();
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var aspect = new RecordingAspect
        {
            EntryHandler = (_, invocation) =>
            {
                invocation.SkipMethodExecution = true;
                invocation.ReturnValue = kind == ExecutionKind.Task || useTask
                    ? completion.Task
                    : new ValueTask(completion.Task);
            }
        };

        //when
        var execution = ExecuteVoid(kind, context, [aspect], _ => throw new AssertionException("Body must not run."));
        Assert.That(execution.IsCompleted, Is.False);
        completion.SetResult();
        await execution;

        //then
        Assert.That(aspect.Calls, Is.EqualTo(EntrySuccessExit));
    }

    [TestCase(ExecutionKind.Task)]
    [TestCase(ExecutionKind.ValueTask)]
    public async Task Execute_Should_Propagate_Exception_When_Asynchronous_Result_Body_Faults(ExecutionKind kind)
    {
        //given
        var context = CreateContext();
        var completion = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var original = new InvalidOperationException("asynchronous body failed");
        var aspect = new RecordingAspect();

        //when
        var execution = kind == ExecutionKind.Task
            ? AspectRunner.ExecuteAsync(context, [aspect], _ => completion.Task)
            : AspectRunner.ExecuteValueTaskAsync(context, [aspect], _ => new ValueTask<int>(completion.Task)).AsTask();
        Assert.That(execution.IsCompleted, Is.False);
        completion.SetException(original);
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(async () => await execution);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(exception, Is.SameAs(original));
            Assert.That(context.Exception, Is.SameAs(original));
            Assert.That(aspect.Calls, Is.EqualTo(EntryExceptionExit));
        }
    }

    [TestCase(ExecutionKind.Task)]
    [TestCase(ExecutionKind.ValueTask)]
    public async Task Execute_Should_Propagate_Exception_When_Asynchronous_Void_Body_Faults(ExecutionKind kind)
    {
        //given
        var context = CreateContext();
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var original = new InvalidOperationException("asynchronous body failed");
        var aspect = new RecordingAspect();

        //when
        var execution = kind == ExecutionKind.Task
            ? AspectRunner.ExecuteAsync(context, [aspect], _ => completion.Task)
            : AspectRunner.ExecuteValueTaskAsync(context, [aspect], _ => new ValueTask(completion.Task)).AsTask();
        Assert.That(execution.IsCompleted, Is.False);
        completion.SetException(original);
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(async () => await execution);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(exception, Is.SameAs(original));
            Assert.That(context.Exception, Is.SameAs(original));
            Assert.That(aspect.Calls, Is.EqualTo(EntryExceptionExit));
        }
    }
}
