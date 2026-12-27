using SimpleBitware.AspectNet.Abstractions.Attributes;

namespace SimpleBitware.AspectNet.Abstractions.Runtime;

/// <summary>
/// Executes aspect pipelines in C# using typed delegates to a woven
/// <c>__AspectNet__&lt;Method&gt;_Body</c> helper with zero runtime reflection.
/// </summary>
public static class AspectRunner
{
    /// <summary>
    /// Executes a synchronous result-producing body within the aspect pipeline.
    /// </summary>
    /// <typeparam name="TResult">The type of the body result.</typeparam>
    /// <param name="context">The shared context for the invocation.</param>
    /// <param name="aspects">The aspects to execute, in nesting order.</param>
    /// <param name="body">The member body to invoke with the context.</param>
    /// <returns>The result after processing by the aspects.</returns>
    public static TResult Execute<TResult>(
        AspectNetAttributeContext context,
        IAspectNetAttribute[] aspects,
        Func<AspectNetAttributeContext, TResult> body)
    {
        ValidateArguments(context, aspects, body);

        var pipeline = () =>
        {
            if (context.SkipMethodExecution)
                return ResolveReturnValue<TResult>(context.ReturnValue);

            var result = body(context);
            context.ReturnValue = result;
            return ResolveReturnValue<TResult>(context.ReturnValue);
        };

        for (var i = aspects.Length - 1; i >= 0; i--)
        {
            var aspect = aspects[i];
            var next = pipeline;
            pipeline = () =>
            {
                try
                {
                    aspect.OnEntry(context);
                    if (context.SkipMethodExecution)
                    {
                        aspect.OnSuccess(context);
                        return ResolveReturnValue<TResult>(context.ReturnValue);
                    }

                    try
                    {
                        var result = next();
                        context.ReturnValue = result;
                        aspect.OnSuccess(context);
                        return ResolveReturnValue<TResult>(context.ReturnValue);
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

                        return ResolveReturnValue<TResult>(context.ReturnValue);
                    }
                }
                finally
                {
                    aspect.OnExit(context);
                }
            };
        }

        return pipeline();
    }

    /// <summary>
    /// Executes a synchronous body within the aspect pipeline.
    /// </summary>
    /// <param name="context">The shared context for the invocation.</param>
    /// <param name="aspects">The aspects to execute, in nesting order.</param>
    /// <param name="body">The member body to invoke with the context.</param>
    public static void Execute(
        AspectNetAttributeContext context,
        IAspectNetAttribute[] aspects,
        Action<AspectNetAttributeContext> body)
    {
        ValidateArguments(context, aspects, body);

        var pipeline = () =>
        {
            if (context.SkipMethodExecution)
                return;

            body(context);
        };

        for (var i = aspects.Length - 1; i >= 0; i--)
        {
            var aspect = aspects[i];
            var next = pipeline;
            pipeline = () =>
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
        }

        pipeline();
    }

    /// <summary>
    /// Executes a task-returning body within the aspect pipeline.
    /// </summary>
    /// <param name="context">The shared context for the invocation.</param>
    /// <param name="aspects">The aspects to execute, in nesting order.</param>
    /// <param name="body">The asynchronous member body to invoke with the context.</param>
    /// <returns>A task representing completion of the pipeline.</returns>
    public static async Task ExecuteAsync(
        AspectNetAttributeContext context,
        IAspectNetAttribute[] aspects,
        Func<AspectNetAttributeContext, Task> body)
    {
        ValidateArguments(context, aspects, body);

        var pipeline = async () =>
        {
            if (context.SkipMethodExecution)
                return;

            await body(context).ConfigureAwait(false);
        };

        for (var i = aspects.Length - 1; i >= 0; i--)
        {
            var aspect = aspects[i];
            var next = pipeline;
            pipeline = async () =>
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
        }

        await pipeline().ConfigureAwait(false);
    }

    /// <summary>
    /// Executes a result-producing task-returning body within the aspect pipeline.
    /// </summary>
    /// <typeparam name="TResult">The type of the body result.</typeparam>
    /// <param name="context">The shared context for the invocation.</param>
    /// <param name="aspects">The aspects to execute, in nesting order.</param>
    /// <param name="body">The asynchronous member body to invoke with the context.</param>
    /// <returns>A task containing the result after processing by the aspects.</returns>
    public static async Task<TResult> ExecuteAsync<TResult>(
        AspectNetAttributeContext context,
        IAspectNetAttribute[] aspects,
        Func<AspectNetAttributeContext, Task<TResult>> body)
    {
        ValidateArguments(context, aspects, body);

        Func<Task<TResult>> pipeline = async () =>
        {
            if (context.SkipMethodExecution)
                return await ResolveTaskReturnValueAsync<TResult>(context.ReturnValue).ConfigureAwait(false);

            var result = await body(context).ConfigureAwait(false);
            context.ReturnValue = result;
            return ResolveReturnValue<TResult>(context.ReturnValue);
        };

        for (var i = aspects.Length - 1; i >= 0; i--)
        {
            var aspect = aspects[i];
            var next = pipeline;
            pipeline = async () =>
            {
                try
                {
                    aspect.OnEntry(context);
                    if (context.SkipMethodExecution)
                    {
                        var skippedResult = await ResolveTaskReturnValueAsync<TResult>(context.ReturnValue).ConfigureAwait(false);
                        context.ReturnValue = skippedResult;
                        aspect.OnSuccess(context);
                        return await ResolveTaskReturnValueAsync<TResult>(context.ReturnValue).ConfigureAwait(false);
                    }

                    try
                    {
                        var result = await next().ConfigureAwait(false);
                        context.ReturnValue = result;
                        aspect.OnSuccess(context);
                        return await ResolveTaskReturnValueAsync<TResult>(context.ReturnValue).ConfigureAwait(false);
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

                        return await ResolveTaskReturnValueAsync<TResult>(context.ReturnValue).ConfigureAwait(false);
                    }
                }
                finally
                {
                    aspect.OnExit(context);
                }
            };
        }

        return await pipeline().ConfigureAwait(false);
    }

    /// <summary>
    /// Executes a value-task-returning body within the aspect pipeline.
    /// </summary>
    /// <param name="context">The shared context for the invocation.</param>
    /// <param name="aspects">The aspects to execute, in nesting order.</param>
    /// <param name="body">The asynchronous member body to invoke with the context.</param>
    /// <returns>A value task representing completion of the pipeline.</returns>
    public static async ValueTask ExecuteValueTaskAsync(
        AspectNetAttributeContext context,
        IAspectNetAttribute[] aspects,
        Func<AspectNetAttributeContext, ValueTask> body)
    {
        ValidateArguments(context, aspects, body);

        Func<ValueTask> pipeline = async () =>
        {
            if (context.SkipMethodExecution)
                return;

            await body(context).ConfigureAwait(false);
        };

        for (var i = aspects.Length - 1; i >= 0; i--)
        {
            var aspect = aspects[i];
            var next = pipeline;
            pipeline = async () =>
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
        }

        await pipeline().ConfigureAwait(false);
    }

    /// <summary>
    /// Executes a result-producing value-task-returning body within the aspect pipeline.
    /// </summary>
    /// <typeparam name="TResult">The type of the body result.</typeparam>
    /// <param name="context">The shared context for the invocation.</param>
    /// <param name="aspects">The aspects to execute, in nesting order.</param>
    /// <param name="body">The asynchronous member body to invoke with the context.</param>
    /// <returns>A value task containing the result after processing by the aspects.</returns>
    public static async ValueTask<TResult> ExecuteValueTaskAsync<TResult>(
        AspectNetAttributeContext context,
        IAspectNetAttribute[] aspects,
        Func<AspectNetAttributeContext, ValueTask<TResult>> body)
    {
        ValidateArguments(context, aspects, body);

        Func<ValueTask<TResult>> pipeline = async () =>
        {
            if (context.SkipMethodExecution)
                return await ResolveValueTaskReturnValueAsync<TResult>(context.ReturnValue).ConfigureAwait(false);

            var result = await body(context).ConfigureAwait(false);
            context.ReturnValue = result;
            return ResolveReturnValue<TResult>(context.ReturnValue);
        };

        for (var i = aspects.Length - 1; i >= 0; i--)
        {
            var aspect = aspects[i];
            var next = pipeline;
            pipeline = async () =>
            {
                try
                {
                    aspect.OnEntry(context);
                    if (context.SkipMethodExecution)
                    {
                        var skippedResult = await ResolveValueTaskReturnValueAsync<TResult>(context.ReturnValue).ConfigureAwait(false);
                        context.ReturnValue = skippedResult;
                        aspect.OnSuccess(context);
                        return await ResolveValueTaskReturnValueAsync<TResult>(context.ReturnValue).ConfigureAwait(false);
                    }

                    try
                    {
                        var result = await next().ConfigureAwait(false);
                        context.ReturnValue = result;
                        aspect.OnSuccess(context);
                        return await ResolveValueTaskReturnValueAsync<TResult>(context.ReturnValue).ConfigureAwait(false);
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

                        return await ResolveValueTaskReturnValueAsync<TResult>(context.ReturnValue).ConfigureAwait(false);
                    }
                }
                finally
                {
                    aspect.OnExit(context);
                }
            };
        }

        return await pipeline().ConfigureAwait(false);
    }

    private static void ValidateArguments(
        AspectNetAttributeContext context,
        IAspectNetAttribute[] aspects,
        Delegate body)
    {
        if (context is null)
            throw new ArgumentNullException(nameof(context));
        if (aspects is null)
            throw new ArgumentNullException(nameof(aspects));
        if (body is null)
            throw new ArgumentNullException(nameof(body));
    }

    private static TResult ResolveReturnValue<TResult>(object? value)
    {
        if (value is TResult typed)
            return typed;

        return default!;
    }

    private static async Task<TResult> ResolveTaskReturnValueAsync<TResult>(object? value)
    {
        if (value is Task<TResult> taskResult)
            return await taskResult.ConfigureAwait(false);

        return ResolveReturnValue<TResult>(value);
    }

    private static async ValueTask<TResult> ResolveValueTaskReturnValueAsync<TResult>(object? value)
    {
        return value switch
        {
            ValueTask<TResult> valueTaskResult => await valueTaskResult.ConfigureAwait(false),
            Task<TResult> taskResult => await taskResult.ConfigureAwait(false),
            _ => ResolveReturnValue<TResult>(value)
        };
    }
}
