using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Abstractions.Runtime;

namespace SimpleBitware.AspectNet.Tests.Unit.Abstractions.Runtime;

public partial class AspectRunnerTests
{
    [TestCase(ExecutionKind.Synchronous, false)]
    [TestCase(ExecutionKind.Synchronous, true)]
    [TestCase(ExecutionKind.Task, false)]
    [TestCase(ExecutionKind.Task, true)]
    [TestCase(ExecutionKind.ValueTask, false)]
    [TestCase(ExecutionKind.ValueTask, true)]
    public async Task Execute_Should_Throw_Replacement_Exception_When_Aspect_Replaces_Exception(ExecutionKind kind, bool returnsResult)
    {
        //given
        var context = CreateContext();
        var original = new InvalidOperationException("body failed");
        var replacement = new ArgumentException("replacement");
        Exception? observedByOuter = null;
        var outer = new RecordingAspect
        {
            ExceptionHandler = (_, invocation) => observedByOuter = invocation.Exception
        };
        var inner = new RecordingAspect
        {
            ExceptionHandler = (_, invocation) => invocation.Exception = replacement
        };

        //when
        var exception = await Assert.ThrowsAsync<ArgumentException>(async () =>
        {
            if (returnsResult)
                await ExecuteResult(kind, context, [outer, inner], _ => throw original);
            else
                await ExecuteVoid(kind, context, [outer, inner], _ => throw original);
        });

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(exception, Is.SameAs(replacement));
            Assert.That(observedByOuter, Is.SameAs(replacement));
            Assert.That(context.Exception, Is.SameAs(replacement));
            Assert.That(inner.Calls, Does.Contain(nameof(IAspectNetAttribute.OnExit)));
            Assert.That(outer.Calls, Does.Contain(nameof(IAspectNetAttribute.OnExit)));
        }
    }

    private static async Task VerifyResultAspectOrder(ExecutionKind kind)
    {
        //given
        var context = CreateContext();
        var calls = new List<string>();
        var outer = CreateRecordingAspect("outer", calls, 42);
        var inner = CreateRecordingAspect("inner", calls, 21);

        //when
        var result = await ExecuteResult(kind, context, [outer, inner], bodyContext =>
        {
            Assert.That(bodyContext, Is.SameAs(context));
            calls.Add("body");
            return 10;
        });

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result, Is.EqualTo(42));
            Assert.That(context.ReturnValue, Is.EqualTo(42));
            Assert.That(calls, Is.EqualTo(new[]
            {
                "outer entry", "inner entry", "body", "inner success", "inner exit", "outer success", "outer exit"
            }));
        }
    }

    private static async Task VerifyVoidAspectOrder(ExecutionKind kind)
    {
        //given
        var context = CreateContext();
        var calls = new List<string>();
        var outer = CreateRecordingAspect("outer", calls);
        var inner = CreateRecordingAspect("inner", calls);

        //when
        await ExecuteVoid(kind, context, [outer, inner], bodyContext =>
        {
            Assert.That(bodyContext, Is.SameAs(context));
            calls.Add("body");
        });

        //then
        Assert.That(calls, Is.EqualTo(new[]
        {
            "outer entry", "inner entry", "body", "inner success", "inner exit", "outer success", "outer exit"
        }));
    }

    private static async Task VerifySkippedResult(ExecutionKind kind)
    {
        //given
        var context = CreateContext();
        var bodyCalled = false;
        var aspect = new RecordingAspect
        {
            EntryHandler = (_, invocation) =>
            {
                invocation.SkipMethodExecution = true;
                invocation.ReturnValue = 21;
            },
            SuccessHandler = (_, invocation) => invocation.ReturnValue = 42
        };

        //when
        var result = await ExecuteResult(kind, context, [aspect], _ =>
        {
            bodyCalled = true;
            return 10;
        });

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result, Is.EqualTo(42));
            Assert.That(bodyCalled, Is.False);
            Assert.That(aspect.Calls, Is.EqualTo(new[] { nameof(IAspectNetAttribute.OnEntry), nameof(IAspectNetAttribute.OnSuccess), nameof(IAspectNetAttribute.OnExit) }));
        }
    }

    private static async Task VerifySkippedVoid(ExecutionKind kind)
    {
        //given
        var context = CreateContext();
        var bodyCalled = false;
        var aspect = new RecordingAspect
        {
            EntryHandler = (_, invocation) => invocation.SkipMethodExecution = true
        };

        //when
        await ExecuteVoid(kind, context, [aspect], _ => bodyCalled = true);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(bodyCalled, Is.False);
            Assert.That(aspect.Calls, Is.EqualTo(new[] { nameof(IAspectNetAttribute.OnEntry), nameof(IAspectNetAttribute.OnSuccess), nameof(IAspectNetAttribute.OnExit) }));
        }
    }

    private static async Task VerifyInitiallySkippedResult(ExecutionKind kind)
    {
        //given
        var context = CreateContext();
        context.SkipMethodExecution = true;
        var bodyCalled = false;

        //when
        var result = await ExecuteResult(kind, context, [], _ =>
        {
            bodyCalled = true;
            return 10;
        });

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result, Is.Zero);
            Assert.That(bodyCalled, Is.False);
        }
    }

    private static async Task VerifyResultExceptionPropagation(ExecutionKind kind)
    {
        //given
        var context = CreateContext();
        var original = new InvalidOperationException("body failed");
        var aspect = new RecordingAspect();

        //when
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await ExecuteResult(kind, context, [aspect], _ => throw original));

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(exception, Is.SameAs(original));
            Assert.That(context.Exception, Is.SameAs(original));
            Assert.That(aspect.Calls, Is.EqualTo(new[] { nameof(IAspectNetAttribute.OnEntry), nameof(IAspectNetAttribute.OnException), nameof(IAspectNetAttribute.OnExit) }));
        }
    }

    private static async Task VerifyResultExceptionSuppression(ExecutionKind kind)
    {
        //given
        var context = CreateContext();
        var original = new InvalidOperationException("body failed");
        var aspect = new RecordingAspect
        {
            ExceptionHandler = (_, invocation) =>
            {
                Assert.That(invocation.Exception, Is.SameAs(original));
                invocation.Exception = null;
                invocation.ReturnValue = 42;
            }
        };

        //when
        var result = await ExecuteResult(kind, context, [aspect], _ => throw original);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result, Is.EqualTo(42));
            Assert.That(context.Exception, Is.Null);
            Assert.That(aspect.Calls, Is.EqualTo(new[] { nameof(IAspectNetAttribute.OnEntry), nameof(IAspectNetAttribute.OnException), nameof(IAspectNetAttribute.OnExit) }));
        }
    }

    private static async Task VerifyVoidExceptionSuppression(ExecutionKind kind)
    {
        //given
        var context = CreateContext();
        var original = new InvalidOperationException("body failed");
        var aspect = new RecordingAspect
        {
            ExceptionHandler = (_, invocation) =>
            {
                Assert.That(invocation.Exception, Is.SameAs(original));
                invocation.Exception = null;
            }
        };

        //when
        await ExecuteVoid(kind, context, [aspect], _ => throw original);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(context.Exception, Is.Null);
            Assert.That(aspect.Calls, Is.EqualTo(new[] { nameof(IAspectNetAttribute.OnEntry), nameof(IAspectNetAttribute.OnException), nameof(IAspectNetAttribute.OnExit) }));
        }
    }

    private static async Task VerifyNullArguments(ExecutionKind kind)
    {
        //given
        var context = CreateContext();
        IAspectNetAttribute[] aspects = [];
        const string bodyName = "body";

        //when
        var resultContext = await Assert.ThrowsAsync<ArgumentNullException>(async () => await ExecuteResult(kind, null!, aspects, _ => 1));
        var resultAspects = await Assert.ThrowsAsync<ArgumentNullException>(async () => await ExecuteResult(kind, context, null!, _ => 1));
        var resultBody = await Assert.ThrowsAsync<ArgumentNullException>(async () => await ExecuteResultWithNullBody(kind, context, aspects));
        var voidContext = await Assert.ThrowsAsync<ArgumentNullException>(async () => await ExecuteVoid(kind, null!, aspects, _ => { }));
        var voidAspects = await Assert.ThrowsAsync<ArgumentNullException>(async () => await ExecuteVoid(kind, context, null!, _ => { }));
        var voidBody = await Assert.ThrowsAsync<ArgumentNullException>(async () => await ExecuteVoidWithNullBody(kind, context, aspects));

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(resultContext!.ParamName, Is.EqualTo(nameof(context)));
            Assert.That(resultAspects!.ParamName, Is.EqualTo(nameof(aspects)));
            Assert.That(resultBody!.ParamName, Is.EqualTo(bodyName));
            Assert.That(voidContext!.ParamName, Is.EqualTo(nameof(context)));
            Assert.That(voidAspects!.ParamName, Is.EqualTo(nameof(aspects)));
            Assert.That(voidBody!.ParamName, Is.EqualTo(bodyName));
        }
    }

    private static AspectNetAttributeContext CreateContext() => new()
    {
        ClassType = typeof(AspectRunnerTests),
        MemberName = "TestMember"
    };

    private static RecordingAspect CreateRecordingAspect(string name, List<string> calls, int? returnValue = null) => new()
    {
        EntryHandler = (_, _) => calls.Add($"{name} entry"),
        SuccessHandler = (_, context) =>
        {
            calls.Add($"{name} success");
            if (returnValue.HasValue)
                context.ReturnValue = returnValue.Value;
        },
        ExitHandler = (_, _) => calls.Add($"{name} exit")
    };

    private static async Task<int> ExecuteResult(
        ExecutionKind kind, AspectNetAttributeContext context, IAspectNetAttribute[] aspects, Func<AspectNetAttributeContext, int> body)
        => kind switch
        {
            ExecutionKind.Synchronous => AspectRunner.Execute(context, aspects, body),
            ExecutionKind.Task => await AspectRunner.ExecuteAsync(context, aspects, c => Task.FromResult(body(c))),
            ExecutionKind.ValueTask => await AspectRunner.ExecuteValueTaskAsync(context, aspects, c => ValueTask.FromResult(body(c))),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };

    private static async Task ExecuteVoid(
        ExecutionKind kind, AspectNetAttributeContext context, IAspectNetAttribute[] aspects, Action<AspectNetAttributeContext> body)
    {
        switch (kind)
        {
            case ExecutionKind.Synchronous:
                AspectRunner.Execute(context, aspects, body);
                break;
            case ExecutionKind.Task:
                await AspectRunner.ExecuteAsync(context, aspects, c =>
                {
                    body(c);
                    return Task.CompletedTask;
                });
                break;
            case ExecutionKind.ValueTask:
                await AspectRunner.ExecuteValueTaskAsync(context, aspects, c =>
                {
                    body(c);
                    return ValueTask.CompletedTask;
                });
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(kind));
        }
    }

    private static async Task ExecuteResultWithNullBody(ExecutionKind kind, AspectNetAttributeContext context, IAspectNetAttribute[] aspects)
    {
        switch (kind)
        {
            case ExecutionKind.Synchronous:
                AspectRunner.Execute<int>(context, aspects, null!);
                break;
            case ExecutionKind.Task:
                await AspectRunner.ExecuteAsync<int>(context, aspects, null!);
                break;
            case ExecutionKind.ValueTask:
                await AspectRunner.ExecuteValueTaskAsync<int>(context, aspects, null!);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(kind));
        }
    }

    private static async Task ExecuteVoidWithNullBody(ExecutionKind kind, AspectNetAttributeContext context, IAspectNetAttribute[] aspects)
    {
        switch (kind)
        {
            case ExecutionKind.Synchronous:
                AspectRunner.Execute(context, aspects, null!);
                break;
            case ExecutionKind.Task:
                await AspectRunner.ExecuteAsync(context, aspects, null!);
                break;
            case ExecutionKind.ValueTask:
                await AspectRunner.ExecuteValueTaskAsync(context, aspects, null!);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(kind));
        }
    }
}
