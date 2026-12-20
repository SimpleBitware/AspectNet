using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Abstractions.Runtime;

namespace SimpleBitware.AspectNet.Tests.Unit.Abstractions.Runtime;

public partial class AsyncAspectRunnerTests
{
    [Test]
    public async Task RunAsync_Task_NullTask_CallsSuccessAndExit()
    {
        //given
        var aspect = new RecordingAspect();
        var context = AspectNetAttributeContextFactory.CreateContext();

        //when
        await AsyncAspectRunner.RunAsync(null, aspect, context);

        //then
        Assert.That(aspect.Calls, Is.EqualTo([nameof(IAspectNetAttribute.OnSuccess), nameof(IAspectNetAttribute.OnExit)]));
    }

    [Test]
    public async Task RunAsync_Task_Success_CallsSuccessAndExit()
    {
        //given
        var aspect = new RecordingAspect();
        var context = AspectNetAttributeContextFactory.CreateContext();

        //when
        await AsyncAspectRunner.RunAsync(Task.CompletedTask, aspect, context);

        //then
        Assert.That(aspect.Calls, Is.EqualTo([nameof(IAspectNetAttribute.OnSuccess), nameof(IAspectNetAttribute.OnExit)]));
    }

    [Test]
    public async Task RunAsync_Task_Fault_RethrowsOriginalExceptionAndCallsExit()
    {
        //given
        var original = new InvalidOperationException("original");
        var aspect = new RecordingAspect();
        var context = AspectNetAttributeContextFactory.CreateContext();

        //when
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => AsyncAspectRunner.RunAsync(Task.FromException(original), aspect, context));

        using (Assert.EnterMultipleScope())
        {
            //then
            Assert.That(ReferenceEquals(exception, original), Is.True);
            Assert.That(aspect.Calls, Is.EqualTo([nameof(IAspectNetAttribute.OnException), nameof(IAspectNetAttribute.OnExit)]));
            Assert.That(ReferenceEquals(context.Exception, original), Is.True);
        }
    }

    [Test]
    public async Task RunAsync_Task_CanReplaceException()
    {
        //given
        var replacement = new ArgumentException("replacement");
        var aspect = new RecordingAspect { ExceptionHandler = (_, context) => context.Exception = replacement };
        var context = AspectNetAttributeContextFactory.CreateContext();

        //when
        var exception = await Assert.ThrowsAsync<ArgumentException>(
            () => AsyncAspectRunner.RunAsync(Task.FromException(new InvalidOperationException()), aspect, context));

        using (Assert.EnterMultipleScope())
        {
            //then
            Assert.That(ReferenceEquals(exception, replacement), Is.True);
            Assert.That(aspect.Calls, Is.EqualTo([nameof(IAspectNetAttribute.OnException), nameof(IAspectNetAttribute.OnExit)]));
        }
    }

    [Test]
    public async Task RunAsync_Task_CanSuppressException()
    {
        //given
        var aspect = new RecordingAspect { ExceptionHandler = (_, context) => context.Exception = null };
        var context = AspectNetAttributeContextFactory.CreateContext();

        //when
        await AsyncAspectRunner.RunAsync(Task.FromException(new InvalidOperationException()), aspect, context);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(aspect.Calls, Is.EqualTo([nameof(IAspectNetAttribute.OnException), nameof(IAspectNetAttribute.OnExit)]));
            Assert.That(context.Exception, Is.Null);
        }
    }

    [Test]
    public async Task RunAsync_TaskOfT_Success_ReturnsResultAndUsesModifiedReturnValue()
    {
        //given
        var aspect = new RecordingAspect
        {
            SuccessHandler = (_, context) => context.ReturnValue = 42
        };
        var context = AspectNetAttributeContextFactory.CreateContext();

        //when
        var result = await AsyncAspectRunner.RunAsync(Task.FromResult(7), aspect, context);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result, Is.EqualTo(42));
            Assert.That(aspect.Calls, Is.EqualTo([nameof(IAspectNetAttribute.OnSuccess), nameof(IAspectNetAttribute.OnExit)]));
        }
    }

    [Test]
    public async Task RunAsync_TaskOfT_NullTask_ReturnsDefaultAndCallsSuccessAndExit()
    {
        //given
        var aspect = new RecordingAspect();
        var context = AspectNetAttributeContextFactory.CreateContext();

        //when
        var result = await AsyncAspectRunner.RunAsync<string>(null, aspect, context);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result, Is.Null);
            Assert.That(aspect.Calls, Is.EqualTo([nameof(IAspectNetAttribute.OnSuccess), nameof(IAspectNetAttribute.OnExit)]));
        }
    }

    [Test]
    public async Task RunAsync_TaskOfT_Fault_RethrowsOriginalExceptionAndCallsExit()
    {
        //given
        var original = new InvalidOperationException("original");
        var aspect = new RecordingAspect();
        var context = AspectNetAttributeContextFactory.CreateContext();

        //when
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => AsyncAspectRunner.RunAsync(Task.FromException<string>(original), aspect, context));

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(ReferenceEquals(exception, original), Is.True);
            Assert.That(aspect.Calls, Is.EqualTo([nameof(IAspectNetAttribute.OnException), nameof(IAspectNetAttribute.OnExit)]));
        }
    }

    [Test]
    public async Task RunAsync_TaskOfT_CanSuppressExceptionAndReturnDefault()
    {
        //given
        var aspect = new RecordingAspect { ExceptionHandler = (_, context) => context.Exception = null };
        var context = AspectNetAttributeContextFactory.CreateContext();

        //when
        var result = await AsyncAspectRunner.RunAsync(Task.FromException<int>(new InvalidOperationException()), aspect, context);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result, Is.Default);
            Assert.That(aspect.Calls, Is.EqualTo([nameof(IAspectNetAttribute.OnException), nameof(IAspectNetAttribute.OnExit)]));
        }
    }

    [Test]
    public async Task RunAsync_ValueTask_Success_CallsSuccessAndExit()
    {
        //given
        var aspect = new RecordingAspect();
        var context = AspectNetAttributeContextFactory.CreateContext();

        //when
        await AsyncAspectRunner.RunAsync(ValueTask.CompletedTask, aspect, context);

        //then
        Assert.That(aspect.Calls, Is.EqualTo([nameof(IAspectNetAttribute.OnSuccess), nameof(IAspectNetAttribute.OnExit)]));
    }

    [Test]
    public async Task RunAsync_ValueTask_Fault_RethrowsOriginalExceptionAndCallsExit()
    {
        //given
        var original = new InvalidOperationException("original");
        var aspect = new RecordingAspect();
        var context = AspectNetAttributeContextFactory.CreateContext();

        //when
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => AsyncAspectRunner.RunAsync(new ValueTask(Task.FromException(original)), aspect, context).AsTask());

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(ReferenceEquals(exception, original), Is.True);
            Assert.That(aspect.Calls, Is.EqualTo([nameof(IAspectNetAttribute.OnException), nameof(IAspectNetAttribute.OnExit)]));
        }
    }

    [Test]
    public async Task RunAsync_ValueTask_CanReplaceAndSuppressExceptions()
    {
        //given
        var replacement = new ArgumentException("replacement");
        var replaceAspect = new RecordingAspect { ExceptionHandler = (_, context) => context.Exception = replacement };
        var replaceContext = AspectNetAttributeContextFactory.CreateContext();

        //when
        var exception = await Assert.ThrowsAsync<ArgumentException>(
            () => AsyncAspectRunner.RunAsync(new ValueTask(Task.FromException(new InvalidOperationException())), replaceAspect, replaceContext).AsTask());

        var suppressAspect = new RecordingAspect { ExceptionHandler = (_, context) => context.Exception = null };
        var suppressContext = AspectNetAttributeContextFactory.CreateContext();

        await AsyncAspectRunner.RunAsync(new ValueTask(Task.FromException(new InvalidOperationException())), suppressAspect, suppressContext);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(ReferenceEquals(exception, replacement), Is.True);
            Assert.That(replaceAspect.Calls, Is.EqualTo([nameof(IAspectNetAttribute.OnException), nameof(IAspectNetAttribute.OnExit)]));
            Assert.That(suppressAspect.Calls, Is.EqualTo([nameof(IAspectNetAttribute.OnException), nameof(IAspectNetAttribute.OnExit)]));
        }
    }

    [Test]
    public async Task RunAsync_ValueTaskOfT_Success_ReturnsModifiedReturnValue()
    {
        //given
        var aspect = new RecordingAspect
        {
            SuccessHandler = (_, context) => context.ReturnValue = 42
        };
        var context = AspectNetAttributeContextFactory.CreateContext();

        //when
        var result = await AsyncAspectRunner.RunAsync(new ValueTask<int>(7), aspect, context);

        //then
        Assert.That(result, Is.EqualTo(42));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(aspect.Calls, Is.EqualTo([nameof(IAspectNetAttribute.OnSuccess), nameof(IAspectNetAttribute.OnExit)]));
        }
    }

    [Test]
    public async Task RunAsync_ValueTaskOfT_Fault_RethrowsOriginalExceptionAndCallsExit()
    {
        //given
        var original = new InvalidOperationException("original");
        var aspect = new RecordingAspect();
        var context = AspectNetAttributeContextFactory.CreateContext();

        //when
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => AsyncAspectRunner.RunAsync(new ValueTask<int>(Task.FromException<int>(original)), aspect, context).AsTask());

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(ReferenceEquals(exception, original), Is.True);
            Assert.That(aspect.Calls, Is.EqualTo([nameof(IAspectNetAttribute.OnException), nameof(IAspectNetAttribute.OnExit)]));
        }
    }

    [Test]
    public async Task RunAsync_ValueTaskOfT_CanReplaceAndSuppressExceptions()
    {
        //given
        var replacement = new ArgumentException("replacement");
        var replaceAspect = new RecordingAspect { ExceptionHandler = (_, context) => context.Exception = replacement };
        var replaceContext = AspectNetAttributeContextFactory.CreateContext();

        //when
        var exception = await Assert.ThrowsAsync<ArgumentException>(
            () => AsyncAspectRunner.RunAsync(new ValueTask<int>(Task.FromException<int>(new InvalidOperationException())),
                replaceAspect, replaceContext).AsTask());

        var suppressAspect = new RecordingAspect { ExceptionHandler = (_, context) => context.Exception = null };
        var suppressContext = AspectNetAttributeContextFactory.CreateContext();

        var result = await AsyncAspectRunner.RunAsync(
            new ValueTask<int>(Task.FromException<int>(new InvalidOperationException())),
            suppressAspect,
            suppressContext);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(ReferenceEquals(exception, replacement), Is.True);
            Assert.That(result, Is.Default);
            Assert.That(replaceAspect.Calls, Is.EqualTo([nameof(IAspectNetAttribute.OnException), nameof(IAspectNetAttribute.OnExit)]));
            Assert.That(suppressAspect.Calls, Is.EqualTo([nameof(IAspectNetAttribute.OnException), nameof(IAspectNetAttribute.OnExit)]));
        }
    }
}
