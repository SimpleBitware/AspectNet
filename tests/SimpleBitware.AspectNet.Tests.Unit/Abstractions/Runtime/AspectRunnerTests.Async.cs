using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Abstractions.Runtime;

namespace SimpleBitware.AspectNet.Tests.Unit.Abstractions.Runtime;

public partial class AspectRunnerTests
{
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
            Assert.That(aspect.Calls, Is.EqualTo(new[] { nameof(IAspectNetAttribute.OnEntry), nameof(IAspectNetAttribute.OnSuccess), nameof(IAspectNetAttribute.OnExit) }));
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
        Assert.That(aspect.Calls, Is.EqualTo(new[] { nameof(IAspectNetAttribute.OnEntry), nameof(IAspectNetAttribute.OnSuccess), nameof(IAspectNetAttribute.OnExit) }));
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
            Assert.That(aspect.Calls, Is.EqualTo(new[] { nameof(IAspectNetAttribute.OnEntry), nameof(IAspectNetAttribute.OnException), nameof(IAspectNetAttribute.OnExit) }));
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
            Assert.That(aspect.Calls, Is.EqualTo(new[] { nameof(IAspectNetAttribute.OnEntry), nameof(IAspectNetAttribute.OnException), nameof(IAspectNetAttribute.OnExit) }));
        }
    }
}
