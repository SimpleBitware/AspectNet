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
    /// <param name="methodOriginalBodyExecutionDelegate">The delegate which executes member's original body.</param>
    /// <returns>The result after processing by the aspects.</returns>
    public static TResult Execute<TResult>(
        AspectNetAttributeContext context,
        IAspectNetAttribute[] aspects,
        Func<AspectNetAttributeContext, TResult> methodOriginalBodyExecutionDelegate)
    {
        ValidateArguments(context, aspects, methodOriginalBodyExecutionDelegate);
        return AspectRunnerPipelineFactory.Build(
            aspects, 
            () =>
            {
                if (context.SkipMethodExecution)
                    return ReturnValueResolver.ResolveReturnValue<TResult>(context.ReturnValue);

                var result = methodOriginalBodyExecutionDelegate(context);
                context.ReturnValue = result;
                return ReturnValueResolver.ResolveReturnValue<TResult>(context.ReturnValue);
            }, 
            (aspect, next) => AspectRunnerPipelineFactory.SyncResultPipeline(context, aspect, next))();
    }

    /// <summary>
    /// Executes a synchronous body within the aspect pipeline.
    /// </summary>
    /// <param name="context">The shared context for the invocation.</param>
    /// <param name="aspects">The aspects to execute, in nesting order.</param>
    /// <param name="methodOriginalBodyExecutionDelegate">The delegate which executes member's original body.</param>
    public static void Execute(
        AspectNetAttributeContext context,
        IAspectNetAttribute[] aspects,
        Action<AspectNetAttributeContext> methodOriginalBodyExecutionDelegate)
    {
        ValidateArguments(context, aspects, methodOriginalBodyExecutionDelegate);
        AspectRunnerPipelineFactory.Build(
            aspects, 
            () =>
            {
                if (context.SkipMethodExecution)
                    return;

                methodOriginalBodyExecutionDelegate(context);
            }, 
            (aspect, next) => AspectRunnerPipelineFactory.SyncPipeline(context, aspect, next))();
    }

    /// <summary>
    /// Executes a task-returning body within the aspect pipeline.
    /// </summary>
    /// <param name="context">The shared context for the invocation.</param>
    /// <param name="aspects">The aspects to execute, in nesting order.</param>
    /// <param name="methodOriginalBodyExecutionDelegate">The delegate which executes member's original body.</param>
    /// <returns>A task representing completion of the pipeline.</returns>
    public static async Task ExecuteAsync(
        AspectNetAttributeContext context,
        IAspectNetAttribute[] aspects,
        Func<AspectNetAttributeContext, Task> methodOriginalBodyExecutionDelegate)
    {
        ValidateArguments(context, aspects, methodOriginalBodyExecutionDelegate);
        await AspectRunnerPipelineFactory.Build(
            aspects, 
            async () =>
            {
                if (context.SkipMethodExecution)
                    return;

                await methodOriginalBodyExecutionDelegate(context).ConfigureAwait(false);
            },
            (aspect, next) => AspectRunnerPipelineFactory.TaskPipeline(context, aspect, next))()
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Executes a result-producing task-returning body within the aspect pipeline.
    /// </summary>
    /// <typeparam name="TResult">The type of the body result.</typeparam>
    /// <param name="context">The shared context for the invocation.</param>
    /// <param name="aspects">The aspects to execute, in nesting order.</param>
    /// <param name="methodOriginalBodyExecutionDelegate">The delegate which executes member's original body.</param>
    /// <returns>A task containing the result after processing by the aspects.</returns>
    public static async Task<TResult> ExecuteAsync<TResult>(
        AspectNetAttributeContext context,
        IAspectNetAttribute[] aspects,
        Func<AspectNetAttributeContext, Task<TResult>> methodOriginalBodyExecutionDelegate)
    {
        ValidateArguments(context, aspects, methodOriginalBodyExecutionDelegate);
        return await AspectRunnerPipelineFactory.Build(
            aspects, 
            async () =>
            {
                if (context.SkipMethodExecution)
                    return await ReturnValueResolver.ResolveTaskReturnValueAsync<TResult>(context.ReturnValue).ConfigureAwait(false);

                var result = await methodOriginalBodyExecutionDelegate(context).ConfigureAwait(false);
                context.ReturnValue = result;
                return ReturnValueResolver.ResolveReturnValue<TResult>(context.ReturnValue);
            },
            (aspect, next) => AspectRunnerPipelineFactory.TaskResultPipeline(context, aspect, next))()
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Executes a value-task-returning body within the aspect pipeline.
    /// </summary>
    /// <param name="context">The shared context for the invocation.</param>
    /// <param name="aspects">The aspects to execute, in nesting order.</param>
    /// <param name="methodOriginalBodyExecutionDelegate">The delegate which executes member's original body.</param>
    /// <returns>A value task representing completion of the pipeline.</returns>
    public static async ValueTask ExecuteValueTaskAsync(
        AspectNetAttributeContext context,
        IAspectNetAttribute[] aspects,
        Func<AspectNetAttributeContext, ValueTask> methodOriginalBodyExecutionDelegate)
    {
        ValidateArguments(context, aspects, methodOriginalBodyExecutionDelegate);
        await AspectRunnerPipelineFactory.Build<Func<ValueTask>>(
            aspects, 
            async () =>
            {
                if (context.SkipMethodExecution)
                    return;

                await methodOriginalBodyExecutionDelegate(context).ConfigureAwait(false);
            },
            (aspect, next) => AspectRunnerPipelineFactory.ValueTaskPipeline(context, aspect, next))()
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Executes a result-producing value-task-returning body within the aspect pipeline.
    /// </summary>
    /// <typeparam name="TResult">The type of the body result.</typeparam>
    /// <param name="context">The shared context for the invocation.</param>
    /// <param name="aspects">The aspects to execute, in nesting order.</param>
    /// <param name="methodOriginalBodyExecutionDelegate">The delegate which executes member's original body.</param>
    /// <returns>A value task containing the result after processing by the aspects.</returns>
    public static async ValueTask<TResult> ExecuteValueTaskAsync<TResult>(
        AspectNetAttributeContext context,
        IAspectNetAttribute[] aspects,
        Func<AspectNetAttributeContext, ValueTask<TResult>> methodOriginalBodyExecutionDelegate)
    {
        ValidateArguments(context, aspects, methodOriginalBodyExecutionDelegate);
        return await AspectRunnerPipelineFactory.Build<Func<ValueTask<TResult>>>(
            aspects, 
            async () =>
            {
                if (context.SkipMethodExecution)
                    return await ReturnValueResolver.ResolveValueTaskReturnValueAsync<TResult>(context.ReturnValue).ConfigureAwait(false);

                var result = await methodOriginalBodyExecutionDelegate(context).ConfigureAwait(false);
                context.ReturnValue = result;
                return ReturnValueResolver.ResolveReturnValue<TResult>(context.ReturnValue);
            },
            (aspect, next) => AspectRunnerPipelineFactory.ValueTaskResultPipeline(context, aspect, next))()
            .ConfigureAwait(false);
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
}
