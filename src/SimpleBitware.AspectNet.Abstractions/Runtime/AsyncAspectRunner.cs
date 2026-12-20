using SimpleBitware.AspectNet.Abstractions.Attributes;

namespace SimpleBitware.AspectNet.Abstractions.Runtime;

/// <summary>
/// Provides runtime execution logic for asynchronous aspect operations.
/// </summary>
/// <remarks>
/// This class contains methods for wrapping Task and Task&lt;T&gt; operations with aspect processing,
/// handling both void and result-returning asynchronous methods.
/// </remarks>
public static class AsyncAspectRunner
{
    /// <summary>
    /// Wraps a Task with aspect processing.
    /// </summary>
    /// <param name="task">The task to wrap, or null to skip execution.</param>
    /// <param name="aspect">The aspect instance to apply.</param>
    /// <param name="context">The aspect context containing execution metadata.</param>
    /// <returns>A task that completes after aspect processing.</returns>
    /// <remarks>
    /// If the task is null, only OnSuccess and OnExit aspect methods are called.
    /// Otherwise, the task is awaited and aspect lifecycle methods are applied.
    /// </remarks>
    public static Task RunAsync(Task? task, IAspectNetAttribute aspect, AspectNetAttributeContext context)
    {
        if (task is null)
        {
            if (context.ReturnValue is Task replacementTask)
            {
                task = replacementTask;
            }
            else
            {
                aspect.OnSuccess(context);
                aspect.OnExit(context);
                return Task.CompletedTask;
            }
        }

        return task.ContinueWith(t =>
            {
                if (t.IsFaulted && t.Exception is not null)
                {
                    var ex = t.Exception.InnerExceptions.Count == 1
                        ? t.Exception.InnerExceptions[0]
                        : t.Exception;

                    if (ShouldRethrowOriginalException(ex, aspect, context))
                        return Task.FromException(ex);
                }
                else if (t.IsCanceled)
                {
                    return Task.FromCanceled(new CancellationToken(true));
                }
                else
                {
                    aspect.OnSuccess(context);
                }

                return Task.CompletedTask;
            }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default)
            .Unwrap()
            .ContinueWith(t =>
            {
                aspect.OnExit(context);
                return t;
            }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default)
            .Unwrap();
    }

    /// <summary>
    /// Wraps a generic Task&lt;T&gt; with aspect processing.
    /// </summary>
    /// <typeparam name="T">The result type of the task.</typeparam>
    /// <param name="task">The generic task to wrap, or null to skip execution.</param>
    /// <param name="aspect">The aspect instance to apply.</param>
    /// <param name="context">The aspect context containing execution metadata.</param>
    /// <returns>The result of the task after aspect processing.</returns>
    /// <remarks>
    /// If the task is null, only OnSuccess and OnExit aspect methods are called and default(T) is returned.
    /// Otherwise, the task is awaited, the result is processed through aspects, and the final result is returned.
    /// </remarks>
    public static Task<T> RunAsync<T>(Task<T>? task, IAspectNetAttribute aspect, AspectNetAttributeContext context)
    {
        if (task is null)
        {
            if (context.ReturnValue is Task<T> replacementTask)
            {
                task = replacementTask;
            }
            else
            {
                aspect.OnSuccess(context);
                aspect.OnExit(context);
                return context.ReturnValue is T value
                    ? Task.FromResult(value)
                    : Task.FromResult<T>(default!);
            }
        }

        return task.ContinueWith(t =>
            {
                if (t.IsFaulted && t.Exception is not null)
                {
                    var ex = t.Exception.InnerExceptions.Count == 1
                        ? t.Exception.InnerExceptions[0]
                        : t.Exception;

                    return ShouldRethrowOriginalException(ex, aspect, context)
                        ? Task.FromException<T>(ex)
                        : Task.FromResult<T>(default!);
                }

                if (t.IsCanceled)
                    return Task.FromCanceled<T>(new CancellationToken(true));

                context.ReturnValue = t.Result;
                aspect.OnSuccess(context);
                return context.ReturnValue is T updated
                    ? Task.FromResult(updated)
                    : Task.FromResult(t.Result);
            }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default)
            .Unwrap()
            .ContinueWith(t =>
            {
                aspect.OnExit(context);
                return t.Status == TaskStatus.RanToCompletion && context.ReturnValue is T contextReturnValue
                    ? Task.FromResult(contextReturnValue)
                    : t;
            }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default)
            .Unwrap();
    }

    /// <summary>
    /// Wraps a ValueTask with aspect processing.
    /// </summary>
    /// <param name="valueTask">The value task to wrap, or null to skip execution.</param>
    /// <param name="aspect">The aspect instance to apply.</param>
    /// <param name="context">The aspect context containing execution metadata.</param>
    /// <returns>A value task that completes after aspect processing.</returns>
    public static async ValueTask RunAsync(ValueTask valueTask, IAspectNetAttribute aspect, AspectNetAttributeContext context)
    {
        try
        {
            await valueTask;
            aspect.OnSuccess(context);
        }
        catch (Exception ex)
        {
            if (ShouldRethrowOriginalException(ex, aspect, context))
                throw;
        }
        finally
        {
            aspect.OnExit(context);
        }
    }

    /// <summary>
    /// Wraps a ValueTask with aspect processing.
    /// </summary>
    /// <param name="valueTask">The value task to wrap, or null to skip execution.</param>
    /// <param name="aspect">The aspect instance to apply.</param>
    /// <param name="context">The aspect context containing execution metadata.</param>
    /// <returns>A value task that completes after aspect processing.</returns>
    public static async ValueTask<T> RunAsync<T>(ValueTask<T> valueTask, IAspectNetAttribute aspect, AspectNetAttributeContext context)
    {
        T result;
        try
        {
            result = await valueTask;
            context.ReturnValue = result;
            aspect.OnSuccess(context);
        }
        catch (Exception ex)
        {
            if (ShouldRethrowOriginalException(ex, aspect, context))
                throw;
        }
        finally
        {
            aspect.OnExit(context);
            result = context.ReturnValue != null ? (T)context.ReturnValue : default!;
        }

        return result;
    }

    private static bool ShouldRethrowOriginalException(Exception ex, IAspectNetAttribute aspect, AspectNetAttributeContext context)
    {
        context.Exception = ex;
        aspect.OnException(context);
        if (context.Exception == ex)
            return true;
        if (context.Exception != null)
            throw context.Exception;
        return false;
    }
}
