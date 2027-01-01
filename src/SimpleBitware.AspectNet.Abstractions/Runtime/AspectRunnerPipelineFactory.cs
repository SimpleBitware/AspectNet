using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Abstractions.Extensions;

namespace SimpleBitware.AspectNet.Abstractions.Runtime;

internal static class AspectRunnerPipelineFactory
{
    public static TDelegate Build<TDelegate>(
        AspectNetAttributeContext context,
        IAspectNetAttribute[] aspects,
        TDelegate terminalStepDelegate,
        Func<AspectNetAttributeContext, IAspectNetAttribute, TDelegate, TDelegate> returnTypeSpecificPipeline) where TDelegate : Delegate
    {
        var pipeline = terminalStepDelegate;
        for (var i = aspects.Length - 1; i >= 0; i--)
        {
            var aspectContext = i == 0 ? context : context.Clone();
            pipeline = returnTypeSpecificPipeline(aspectContext, aspects[i], pipeline);
        }
        return pipeline;
    }

    public static Func<TResult> SyncResultTerminalStep<TResult>(
        AspectNetAttributeContext context,
        Func<AspectNetAttributeContext, TResult> methodOriginalBodyExecutionDelegate) => () =>
    {
        if (context.SkipMethodExecution)
            return ReturnValueResolver.ResolveReturnValue<TResult>(context.ReturnValue);

        var result = methodOriginalBodyExecutionDelegate(context);
        context.ReturnValue = result;
        return ReturnValueResolver.ResolveReturnValue<TResult>(context.ReturnValue);
    };

    public static Action SyncTerminalStep(
        AspectNetAttributeContext context,
        Action<AspectNetAttributeContext> methodOriginalBodyExecutionDelegate) => () =>
    {
        if (context.SkipMethodExecution)
            return;

        methodOriginalBodyExecutionDelegate(context);
    };

    public static Func<Task> TaskTerminalStep(
        AspectNetAttributeContext context,
        Func<AspectNetAttributeContext, Task> methodOriginalBodyExecutionDelegate) => async () =>
    {
        if (context.SkipMethodExecution)
            return;

        await methodOriginalBodyExecutionDelegate(context).ConfigureAwait(false);
    };

    public static Func<Task<TResult>> TaskResultTerminalStep<TResult>(
        AspectNetAttributeContext context,
        Func<AspectNetAttributeContext, Task<TResult>> methodOriginalBodyExecutionDelegate) => async () =>
    {
        if (context.SkipMethodExecution)
            return await ReturnValueResolver.ResolveTaskReturnValueAsync<TResult>(context.ReturnValue).ConfigureAwait(false);

        var result = await methodOriginalBodyExecutionDelegate(context).ConfigureAwait(false);
        context.ReturnValue = result;
        return ReturnValueResolver.ResolveReturnValue<TResult>(context.ReturnValue);
    };

    public static Func<ValueTask> ValueTaskTerminalStep(
        AspectNetAttributeContext context,
        Func<AspectNetAttributeContext, ValueTask> methodOriginalBodyExecutionDelegate) => async () =>
    {
        if (context.SkipMethodExecution)
            return;

        await methodOriginalBodyExecutionDelegate(context).ConfigureAwait(false);
    };

    public static Func<ValueTask<TResult>> ValueTaskResultTerminalStep<TResult>(
        AspectNetAttributeContext context,
        Func<AspectNetAttributeContext, ValueTask<TResult>> methodOriginalBodyExecutionDelegate) => async () =>
    {
        if (context.SkipMethodExecution)
            return await ReturnValueResolver.ResolveValueTaskReturnValueAsync<TResult>(context.ReturnValue).ConfigureAwait(false);

        var result = await methodOriginalBodyExecutionDelegate(context).ConfigureAwait(false);
        context.ReturnValue = result;
        return ReturnValueResolver.ResolveReturnValue<TResult>(context.ReturnValue);
    };

    public static Func<TResult> SyncResultPipeline<TResult>(AspectNetAttributeContext context, IAspectNetAttribute aspect, Func<TResult> next) => () =>
    {
        try
        {
            aspect.OnEntry(context);
            if (context.SkipMethodExecution)
            {
                aspect.OnSuccess(context);
                return ReturnValueResolver.ResolveReturnValue<TResult>(context.ReturnValue);
            }

            try
            {
                var result = next();
                context.ReturnValue = result;
                aspect.OnSuccess(context);
                return ReturnValueResolver.ResolveReturnValue<TResult>(context.ReturnValue);
            }
            catch (Exception ex)
            {
                context.Exception = ex;
                aspect.OnException(context);

                if (context.Exception is not { } exception)
                    return ReturnValueResolver.ResolveReturnValue<TResult>(context.ReturnValue);
                if (ReferenceEquals(exception, ex))
                    throw;
                throw exception;
            }
        }
        finally
        {
            aspect.OnExit(context);
        }
    };

    public static Action SyncPipeline(AspectNetAttributeContext context, IAspectNetAttribute aspect, Action next) => () =>
    {
        try
        {
            aspect.OnEntry(context);
            if (context.SkipMethodExecution)
            {
                aspect.OnSuccess(context);
                return;
            }

            try
            {
                next();
                aspect.OnSuccess(context);
            }
            catch (Exception ex)
            {
                context.Exception = ex;
                aspect.OnException(context);
                if (context.Exception is { } exception)
                {
                    if (ReferenceEquals(exception, ex))
                        throw;
                    throw exception;
                }
            }
        }
        finally
        {
            aspect.OnExit(context);
        }
    };

    public static Func<Task> TaskPipeline(AspectNetAttributeContext context, IAspectNetAttribute aspect, Func<Task> next) => async () =>
    {
        try
        {
            aspect.OnEntry(context);
            if (context.SkipMethodExecution)
            {
                if (context.ReturnValue is Task skippedTask)
                    await skippedTask.ConfigureAwait(false);

                aspect.OnSuccess(context);
                return;
            }

            try
            {
                await next().ConfigureAwait(false);
                aspect.OnSuccess(context);
            }
            catch (Exception ex)
            {
                context.Exception = ex;
                aspect.OnException(context);
                if (context.Exception is { } exception)
                {
                    if (ReferenceEquals(exception, ex))
                        throw;
                    throw exception;
                }
            }
        }
        finally
        {
            aspect.OnExit(context);
        }
    };

    public static Func<Task<TResult>> TaskResultPipeline<TResult>(AspectNetAttributeContext context, IAspectNetAttribute aspect, Func<Task<TResult>> next) => async () =>
    {
        try
        {
            aspect.OnEntry(context);
            if (context.SkipMethodExecution)
            {
                var skippedResult = await ReturnValueResolver.ResolveTaskReturnValueAsync<TResult>(context.ReturnValue).ConfigureAwait(false);
                context.ReturnValue = skippedResult;
                aspect.OnSuccess(context);
                return await ReturnValueResolver.ResolveTaskReturnValueAsync<TResult>(context.ReturnValue).ConfigureAwait(false);
            }

            try
            {
                var result = await next().ConfigureAwait(false);
                context.ReturnValue = result;
                aspect.OnSuccess(context);
                return await ReturnValueResolver.ResolveTaskReturnValueAsync<TResult>(context.ReturnValue).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                context.Exception = ex;
                aspect.OnException(context);

                if (context.Exception is not { } exception)
                    return await ReturnValueResolver.ResolveTaskReturnValueAsync<TResult>(context.ReturnValue).ConfigureAwait(false);
                if (ReferenceEquals(exception, ex))
                    throw;
                throw exception;
            }
        }
        finally
        {
            aspect.OnExit(context);
        }
    };

    public static Func<ValueTask> ValueTaskPipeline(AspectNetAttributeContext context, IAspectNetAttribute aspect, Func<ValueTask> next) => async () =>
    {
        try
        {
            aspect.OnEntry(context);
            if (context.SkipMethodExecution)
            {
                switch (context.ReturnValue)
                {
                    case ValueTask skippedValueTask:
                        await skippedValueTask.ConfigureAwait(false);
                        break;
                    case Task skippedTask:
                        await skippedTask.ConfigureAwait(false);
                        break;
                }

                aspect.OnSuccess(context);
                return;
            }

            try
            {
                await next().ConfigureAwait(false);
                aspect.OnSuccess(context);
            }
            catch (Exception ex)
            {
                context.Exception = ex;
                aspect.OnException(context);
                if (context.Exception is { } exception)
                {
                    if (ReferenceEquals(exception, ex))
                        throw;
                    throw exception;
                }
            }
        }
        finally
        {
            aspect.OnExit(context);
        }
    };

    public static Func<ValueTask<TResult>> ValueTaskResultPipeline<TResult>(AspectNetAttributeContext context, IAspectNetAttribute aspect, Func<ValueTask<TResult>> next) => async () =>
    {
        try
        {
            aspect.OnEntry(context);
            if (context.SkipMethodExecution)
            {
                var skippedResult = await ReturnValueResolver.ResolveValueTaskReturnValueAsync<TResult>(context.ReturnValue).ConfigureAwait(false);
                context.ReturnValue = skippedResult;
                aspect.OnSuccess(context);
                return await ReturnValueResolver.ResolveValueTaskReturnValueAsync<TResult>(context.ReturnValue).ConfigureAwait(false);
            }

            try
            {
                var result = await next().ConfigureAwait(false);
                context.ReturnValue = result;
                aspect.OnSuccess(context);
                return await ReturnValueResolver.ResolveValueTaskReturnValueAsync<TResult>(context.ReturnValue).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                context.Exception = ex;
                aspect.OnException(context);

                if (context.Exception is not { } exception)
                    return await ReturnValueResolver.ResolveValueTaskReturnValueAsync<TResult>(context.ReturnValue).ConfigureAwait(false);
                if (ReferenceEquals(exception, ex))
                    throw;
                throw exception;
            }
        }
        finally
        {
            aspect.OnExit(context);
        }
    };
}
