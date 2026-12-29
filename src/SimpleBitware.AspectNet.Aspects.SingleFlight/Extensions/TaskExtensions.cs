namespace SimpleBitware.AspectNet.Aspects.SingleFlight.Extensions;

/// <summary>
/// This class provides netstandard2.0 compatibility extensions for <see cref="Task"/> and <see cref="Task{TResult}"/>.
/// </summary>
internal static class TaskExtensions
{
    public static Task WaitAsync(this Task task, CancellationToken cancellationToken)
    {
        if (task.IsCompleted || !cancellationToken.CanBeCanceled)
            return task;

        return WaitAsyncInternal(task, cancellationToken);
    }

    private static async Task WaitAsyncInternal(Task task, CancellationToken cancellationToken)
    {
        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using (cancellationToken.Register(
                   state => ((TaskCompletionSource<bool>)state!).TrySetCanceled(cancellationToken),
                   tcs,
                   useSynchronizationContext: false))
        {
            var completed = await Task.WhenAny(task, tcs.Task).ConfigureAwait(false);
            if (completed == tcs.Task)
                throw new OperationCanceledException(cancellationToken);
        }

        await task.ConfigureAwait(false);
    }
    
    public static Task<T> WaitAsync<T>(this Task<T> task, CancellationToken cancellationToken)
    {
        if (task.IsCompleted || !cancellationToken.CanBeCanceled)
            return task;

        return WaitAsyncInternal(task, cancellationToken);
    }

    private static async Task<T> WaitAsyncInternal<T>(Task<T> task, CancellationToken cancellationToken)
    {
        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using (cancellationToken.Register(
                   state => ((TaskCompletionSource<bool>)state!).TrySetCanceled(cancellationToken),
                   tcs,
                   useSynchronizationContext: false))
        {
            var completed = await Task.WhenAny(task, tcs.Task).ConfigureAwait(false);
            if (completed == tcs.Task)
                throw new OperationCanceledException(cancellationToken);
        }

        return await task.ConfigureAwait(false);
    }
}
