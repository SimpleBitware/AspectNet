using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Abstractions.Runtime;

namespace SimpleBitware.AspectNet.Tests.Unit.Abstractions.Runtime;

public partial class AspectRunnerTests
{
    private static readonly bool[] BooleanArray = [false, true];
    private const string SkippedSuccess = nameof(SkippedSuccess);
    private static readonly string[] CallbackNames =
    [
        nameof(IAspectNetAttribute.OnEntry), nameof(IAspectNetAttribute.OnSuccess), SkippedSuccess,
        nameof(IAspectNetAttribute.OnException), nameof(IAspectNetAttribute.OnExit)
    ];
    private static readonly string[] EntryExit = [nameof(IAspectNetAttribute.OnEntry), nameof(IAspectNetAttribute.OnExit)];
    private static readonly string[] EntrySuccessExit = [nameof(IAspectNetAttribute.OnEntry), nameof(IAspectNetAttribute.OnSuccess), nameof(IAspectNetAttribute.OnExit)];
    private static readonly string[] EntryExceptionExit = [nameof(IAspectNetAttribute.OnEntry), nameof(IAspectNetAttribute.OnException), nameof(IAspectNetAttribute.OnExit)];
    private static readonly string[] EntrySuccessExceptionExit = [nameof(IAspectNetAttribute.OnEntry), nameof(IAspectNetAttribute.OnSuccess), nameof(IAspectNetAttribute.OnException), nameof(IAspectNetAttribute.OnExit)];

    [TestCase(ExecutionKind.Synchronous, false)]
    [TestCase(ExecutionKind.Synchronous, true)]
    [TestCase(ExecutionKind.Task, false)]
    [TestCase(ExecutionKind.Task, true)]
    [TestCase(ExecutionKind.ValueTask, false)]
    [TestCase(ExecutionKind.ValueTask, true)]
    public async Task Execute_Should_Isolate_Aspect_Contexts_When_Aspects_Are_Nested(ExecutionKind kind, bool returnsResult)
    {
        //given
        const string key = "state";
        var instance = new object();
        var context = new AspectNetAttributeContext
        {
            Instance = instance,
            ClassType = typeof(AspectRunnerTests),
            MemberName = nameof(Execute_Should_Isolate_Aspect_Contexts_When_Aspects_Are_Nested),
            ReturnType = typeof(int),
            Parameters = { ["value"] = new AspectNetParameterInfo(typeof(int), 7) },
            ReturnValue = 99,
            Exception = new InvalidOperationException()
        };
        var contexts = new AspectNetAttributeContext?[3];
        var aspects = Enumerable.Range(0, contexts.Length).Select(index => new RecordingAspect
        {
            EntryHandler = (_, invocation) =>
            {
                contexts[index] = invocation;
                if (index > 0)
                {
                    Assert.That(invocation.Data, Is.Empty);
                    Assert.That(invocation.ReturnValue, Is.Null);
                    Assert.That(invocation.Exception, Is.Null);
                    Assert.That(invocation.SkipMethodExecution, Is.False);
                }
                invocation.Data[key] = index;
            },
            SuccessHandler = (_, invocation) =>
            {
                Assert.That(invocation, Is.SameAs(contexts[index]));
                Assert.That(invocation.Data[key], Is.EqualTo(index));
                if (returnsResult)
                    invocation.ReturnValue = (int)invocation.ReturnValue! + 1;
            },
            ExitHandler = (_, invocation) => Assert.That(invocation, Is.SameAs(contexts[index]))
        }).ToArray<IAspectNetAttribute>();

        //when
        var result = 0;
        if (returnsResult)
            result = await ExecuteResult(kind, context, aspects, _ => 10);
        else
            await ExecuteVoid(kind, context, aspects, _ => { });

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(contexts[0], Is.SameAs(context));
            Assert.That(contexts[1], Is.Not.SameAs(contexts[0]));
            Assert.That(contexts[2], Is.Not.SameAs(contexts[1]));
            Assert.That(contexts[2], Is.Not.SameAs(contexts[0]));
            foreach (var invocation in contexts)
            {
                Assert.That(invocation!.Instance, Is.SameAs(instance));
                Assert.That(invocation.ClassType, Is.EqualTo(context.ClassType));
                Assert.That(invocation.MemberName, Is.EqualTo(context.MemberName));
                Assert.That(invocation.ReturnType, Is.EqualTo(context.ReturnType));
                Assert.That(invocation.Parameters, Is.SameAs(context.Parameters));
            }
            if (returnsResult)
                Assert.That(result, Is.EqualTo(13));
        }
    }

    [TestCase(ExecutionKind.Synchronous, false)]
    [TestCase(ExecutionKind.Synchronous, true)]
    [TestCase(ExecutionKind.Task, false)]
    [TestCase(ExecutionKind.Task, true)]
    [TestCase(ExecutionKind.ValueTask, false)]
    [TestCase(ExecutionKind.ValueTask, true)]
    public async Task Execute_Should_Keep_Data_Per_Aspect_When_Body_Throws(ExecutionKind kind, bool returnsResult)
    {
        //given
        const string key = "state";
        var context = CreateContext();
        var failure = new InvalidOperationException("body failed");
        var outer = new RecordingAspect
        {
            EntryHandler = (_, invocation) => invocation.Data[key] = "outer",
            ExceptionHandler = (_, invocation) =>
            {
                Assert.That(invocation.Data[key], Is.EqualTo("outer"));
                Assert.That(invocation.Exception, Is.SameAs(failure));
                invocation.Exception = null;
                invocation.ReturnValue = 42;
            }
        };
        var inner = new RecordingAspect
        {
            EntryHandler = (_, invocation) => invocation.Data[key] = "inner",
            ExceptionHandler = (_, invocation) =>
            {
                Assert.That(invocation.Data[key], Is.EqualTo("inner"));
                Assert.That(invocation.Exception, Is.SameAs(failure));
            },
            ExitHandler = (_, invocation) => Assert.That(invocation.Data[key], Is.EqualTo("inner"))
        };

        //when
        var result = 0;
        if (returnsResult)
            result = await ExecuteResult(kind, context, [outer, inner], _ => throw failure);
        else
            await ExecuteVoid(kind, context, [outer, inner], _ => throw failure);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(context.Data[key], Is.EqualTo("outer"));
            Assert.That(context.Exception, Is.Null);
            Assert.That(inner.Calls, Is.EqualTo(EntryExceptionExit));
            Assert.That(outer.Calls, Is.EqualTo(EntryExceptionExit));
            if (returnsResult)
                Assert.That(result, Is.EqualTo(42));
        }
    }

    private static IEnumerable<TestCaseData> CallbackFailureCases()
    {
        return from kind in Enum.GetValues<ExecutionKind>()
            from returnsResult in BooleanArray
            from callback in CallbackNames
            select new TestCaseData(kind, returnsResult, callback);
    }

    [TestCaseSource(nameof(CallbackFailureCases))]
    public async Task Execute_Should_Propagate_Callback_Failure_To_Outer_Aspect_When_Inner_Callback_Throws(
        ExecutionKind kind, bool returnsResult, string callback)
    {
        //given
        var context = CreateContext();
        var bodyFailure = new InvalidOperationException("body failed");
        var callbackFailure = new ArgumentException("callback failed");
        var bodyCalled = false;
        Exception? observedByOuter = null;
        var outer = new RecordingAspect
        {
            ExceptionHandler = (_, invocation) => observedByOuter = invocation.Exception
        };
        var inner = new RecordingAspect
        {
            EntryHandler = (_, invocation) =>
            {
                if (callback == nameof(IAspectNetAttribute.OnEntry))
                    throw callbackFailure;
                if (callback == SkippedSuccess)
                    invocation.SkipMethodExecution = true;
            },
            SuccessHandler = (_, _) =>
            {
                if (callback is nameof(IAspectNetAttribute.OnSuccess) or SkippedSuccess)
                    throw callbackFailure;
            },
            ExceptionHandler = (_, _) =>
            {
                if (callback == nameof(IAspectNetAttribute.OnException))
                    throw callbackFailure;
            },
            ExitHandler = (_, _) =>
            {
                if (callback == nameof(IAspectNetAttribute.OnExit))
                    throw callbackFailure;
            }
        };

        //when
        var exception = await Assert.ThrowsAsync<ArgumentException>(async () =>
        {
            if (returnsResult)
                await ExecuteResult(kind, context, [outer, inner], _ => { Body(); return 10; });
            else
                await ExecuteVoid(kind, context, [outer, inner], _ => Body());
        });

        //then
        var expectedInnerCalls = callback switch
        {
            nameof(IAspectNetAttribute.OnEntry) => EntryExit,
            nameof(IAspectNetAttribute.OnSuccess) => EntrySuccessExceptionExit,
            SkippedSuccess => EntrySuccessExit,
            nameof(IAspectNetAttribute.OnException) => EntryExceptionExit,
            _ => EntrySuccessExit
        };
        using (Assert.EnterMultipleScope())
        {
            Assert.That(exception, Is.SameAs(callbackFailure));
            Assert.That(observedByOuter, Is.SameAs(callbackFailure));
            Assert.That(context.Exception, Is.SameAs(callbackFailure));
            Assert.That(bodyCalled, Is.EqualTo(callback is not (nameof(IAspectNetAttribute.OnEntry) or SkippedSuccess)));
            Assert.That(inner.Calls, Is.EqualTo(expectedInnerCalls));
            Assert.That(outer.Calls, Is.EqualTo(EntryExceptionExit));
        }

        return;

        void Body()
        {
            bodyCalled = true;
            if (callback == nameof(IAspectNetAttribute.OnException))
                throw bodyFailure;
        }
    }

    [TestCase(ExecutionKind.Synchronous, false)]
    [TestCase(ExecutionKind.Synchronous, true)]
    [TestCase(ExecutionKind.Task, false)]
    [TestCase(ExecutionKind.Task, true)]
    [TestCase(ExecutionKind.ValueTask, false)]
    [TestCase(ExecutionKind.ValueTask, true)]
    public async Task Execute_Should_Leave_Inner_Aspects_Unentered_When_Nested_Aspect_Skips(ExecutionKind kind, bool returnsResult)
    {
        //given
        var context = CreateContext();
        var bodyCalled = false;
        var outer = new RecordingAspect();
        var skipping = new RecordingAspect
        {
            EntryHandler = (_, invocation) =>
            {
                invocation.SkipMethodExecution = true;
                invocation.ReturnValue = 42;
            }
        };
        var inner = new RecordingAspect();
        var result = 0;

        //when
        if (returnsResult)
            result = await ExecuteResult(kind, context, [outer, skipping, inner], _ => { bodyCalled = true; return 10; });
        else
            await ExecuteVoid(kind, context, [outer, skipping, inner], _ => bodyCalled = true);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(bodyCalled, Is.False);
            Assert.That(inner.Calls, Is.Empty);
            Assert.That(skipping.Calls, Is.EqualTo(EntrySuccessExit));
            Assert.That(outer.Calls, Is.EqualTo(EntrySuccessExit));
            Assert.That(context.SkipMethodExecution, Is.False);
            if (returnsResult)
            {
                Assert.That(context.ReturnValue, Is.EqualTo(42));
                Assert.That(result, Is.EqualTo(42));
            }
        }
    }

    [TestCase(ExecutionKind.Synchronous, false)]
    [TestCase(ExecutionKind.Synchronous, true)]
    [TestCase(ExecutionKind.Task, false)]
    [TestCase(ExecutionKind.Task, true)]
    [TestCase(ExecutionKind.ValueTask, false)]
    [TestCase(ExecutionKind.ValueTask, true)]
    public async Task Execute_Should_Run_Outer_Success_When_Inner_Aspect_Suppresses_Exception(ExecutionKind kind, bool returnsResult)
    {
        //given
        var context = CreateContext();
        var failure = new InvalidOperationException("body failed");
        var outer = new RecordingAspect();
        var inner = new RecordingAspect
        {
            ExceptionHandler = (_, invocation) =>
            {
                invocation.Exception = null;
                invocation.ReturnValue = 42;
            }
        };
        var result = 0;

        //when
        if (returnsResult)
            result = await ExecuteResult(kind, context, [outer, inner], _ => throw failure);
        else
            await ExecuteVoid(kind, context, [outer, inner], _ => throw failure);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(context.Exception, Is.Null);
            Assert.That(inner.Calls, Is.EqualTo(EntryExceptionExit));
            Assert.That(outer.Calls, Is.EqualTo(EntrySuccessExit));
            if (returnsResult)
            {
                Assert.That(context.ReturnValue, Is.EqualTo(42));
                Assert.That(result, Is.EqualTo(42));
            }
        }
    }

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
        var calls = new List<(string? Aspect, string Method)>();
        RecordingAspect outer;
        RecordingAspect inner;
        outer = CreateRecordingAspect(nameof(outer), calls, 42);
        inner = CreateRecordingAspect(nameof(inner), calls, 21);
        int Body(AspectNetAttributeContext bodyContext)
        {
            Assert.That(bodyContext, Is.SameAs(context));
            calls.Add((null, nameof(Body)));
            return 10;
        }

        //when
        var result = await ExecuteResult(kind, context, [outer, inner], Body);

        //then
        (string? Aspect, string Method)[] expectedCalls =
        [
            (nameof(outer), nameof(IAspectNetAttribute.OnEntry)), (nameof(inner), nameof(IAspectNetAttribute.OnEntry)),
            (null, nameof(Body)), (nameof(inner), nameof(IAspectNetAttribute.OnSuccess)),
            (nameof(inner), nameof(IAspectNetAttribute.OnExit)), (nameof(outer), nameof(IAspectNetAttribute.OnSuccess)),
            (nameof(outer), nameof(IAspectNetAttribute.OnExit))
        ];
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result, Is.EqualTo(42));
            Assert.That(context.ReturnValue, Is.EqualTo(42));
            Assert.That(calls, Is.EqualTo(expectedCalls));
        }
    }

    private static async Task VerifyVoidAspectOrder(ExecutionKind kind)
    {
        //given
        var context = CreateContext();
        var calls = new List<(string? Aspect, string Method)>();
        RecordingAspect outer;
        RecordingAspect inner;
        outer = CreateRecordingAspect(nameof(outer), calls);
        inner = CreateRecordingAspect(nameof(inner), calls);
        void Body(AspectNetAttributeContext bodyContext)
        {
            Assert.That(bodyContext, Is.SameAs(context));
            calls.Add((null, nameof(Body)));
        }

        //when
        await ExecuteVoid(kind, context, [outer, inner], Body);

        //then
        (string? Aspect, string Method)[] expectedCalls =
        [
            (nameof(outer), nameof(IAspectNetAttribute.OnEntry)), (nameof(inner), nameof(IAspectNetAttribute.OnEntry)),
            (null, nameof(Body)), (nameof(inner), nameof(IAspectNetAttribute.OnSuccess)),
            (nameof(inner), nameof(IAspectNetAttribute.OnExit)), (nameof(outer), nameof(IAspectNetAttribute.OnSuccess)),
            (nameof(outer), nameof(IAspectNetAttribute.OnExit))
        ];
        Assert.That(calls, Is.EqualTo(expectedCalls));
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
            Assert.That(aspect.Calls, Is.EqualTo(EntrySuccessExit));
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
            Assert.That(aspect.Calls, Is.EqualTo(EntrySuccessExit));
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
            Assert.That(aspect.Calls, Is.EqualTo(EntryExceptionExit));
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
            Assert.That(aspect.Calls, Is.EqualTo(EntryExceptionExit));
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
            Assert.That(aspect.Calls, Is.EqualTo(EntryExceptionExit));
        }
    }

    private static async Task VerifyNullArguments(ExecutionKind kind)
    {
        //given
        var context = CreateContext();
        IAspectNetAttribute[] aspects = [];
        Func<AspectNetAttributeContext, int> body = _ => 1;

        //when
        var resultContext = await Assert.ThrowsAsync<ArgumentNullException>(async () => await ExecuteResult(kind, null!, aspects, body));
        var resultAspects = await Assert.ThrowsAsync<ArgumentNullException>(async () => await ExecuteResult(kind, context, null!, body));
        var resultBody = await Assert.ThrowsAsync<ArgumentNullException>(async () => await ExecuteResultWithNullBody(kind, context, aspects));
        var voidContext = await Assert.ThrowsAsync<ArgumentNullException>(async () => await ExecuteVoid(kind, null!, aspects, _ => { }));
        var voidAspects = await Assert.ThrowsAsync<ArgumentNullException>(async () => await ExecuteVoid(kind, context, null!, _ => { }));
        var voidBody = await Assert.ThrowsAsync<ArgumentNullException>(async () => await ExecuteVoidWithNullBody(kind, context, aspects));

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(resultContext!.ParamName, Is.EqualTo(nameof(context)));
            Assert.That(resultAspects!.ParamName, Is.EqualTo(nameof(aspects)));
            Assert.That(resultBody!.ParamName, Is.EqualTo(nameof(body)));
            Assert.That(voidContext!.ParamName, Is.EqualTo(nameof(context)));
            Assert.That(voidAspects!.ParamName, Is.EqualTo(nameof(aspects)));
            Assert.That(voidBody!.ParamName, Is.EqualTo(nameof(body)));
        }
    }

    private static AspectNetAttributeContext CreateContext() => new()
    {
        ClassType = typeof(AspectRunnerTests),
        MemberName = nameof(CreateContext)
    };

    private static RecordingAspect CreateRecordingAspect(string name, List<(string? Aspect, string Method)> calls, int? returnValue = null) => new()
    {
        EntryHandler = (_, _) => calls.Add((name, nameof(IAspectNetAttribute.OnEntry))),
        SuccessHandler = (_, context) =>
        {
            calls.Add((name, nameof(IAspectNetAttribute.OnSuccess)));
            if (returnValue.HasValue)
                context.ReturnValue = returnValue.Value;
        },
        ExitHandler = (_, _) => calls.Add((name, nameof(IAspectNetAttribute.OnExit)))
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
