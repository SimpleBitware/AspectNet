using System.Collections.Concurrent;
using System.Reflection;
using SimpleBitware.AspectNet.Aspects.SingleFlight.Extensions;

namespace SimpleBitware.AspectNet.Aspects.SingleFlight.Runtime;

/// <summary>
/// Coordinates callers sharing an asynchronous operation, including per-caller cancellation.
/// </summary>
public sealed class AsyncFlight : IDisposable
{
    private static readonly ConcurrentDictionary<Type, Func<Task<Task>, Task>> GenericUnwrapCache = new();
    private static readonly ConcurrentDictionary<Type, Func<Task, CancellationToken, Task>> GenericWaitAsyncCache = new();
    private static readonly ConcurrentDictionary<Type, Func<object?, Task>> CompletedTaskCache = new();
    
    private readonly CancellationTokenSource flightCancellationTokenSource = new();
    private readonly TaskCompletionSource<Task> taskCompletionSource = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly ConcurrentBag<CancellationTokenRegistration> registrations = [];

    private volatile Task? attachedTask;
    private int activeCallers = 1; // Starts with the leader
    private int completedOrAllCallersCanceled;
    private int disposed;

    /// <summary>
    /// Gets the cancellation token supplied to the shared asynchronous operation.
    /// It is canceled when every active caller cancels.
    /// </summary>
    public CancellationToken ExecutionToken => flightCancellationTokenSource.Token;

    /// <summary>
    /// Attempts to join the flight.
    /// </summary>
    /// <returns>Returns true if the caller successfully joined the flight, false otherwise.</returns>
    public bool TryJoin()
    {
        while (true)
        {
            if (Volatile.Read(ref completedOrAllCallersCanceled) != 0)
                return false;

            var current = Volatile.Read(ref activeCallers);
            if (current <= 0)
                return false;

            if (Interlocked.CompareExchange(ref activeCallers, current + 1, current) == current)
                return true;
        }
    }

    /// <summary>
    /// Publishes the leader's result so waiting callers can complete with the shared outcome.
    /// </summary>
    /// <param name="taskResultType">
    /// The result type for <see cref="Task{TResult}"/>, or <see langword="null"/> for a non-generic <see cref="Task"/>.
    /// </param>
    /// <param name="result">The result value, or <see langword="null"/> for a non-generic task.</param>
    public void AttachResult(Type? taskResultType, object? result)
    {
        var task = taskResultType == null
            ? Task.CompletedTask
            : CompletedTaskCache.GetOrAdd(taskResultType, CreateCompletedTaskFactory)(result);

        attachedTask = task;
        taskCompletionSource.TrySetResult(task);
    }

    /// <summary>
    /// Completes waiting callers with an exception when the leader fails before attaching its task result.
    /// </summary>
    /// <param name="exception">The exception raised by the leader.</param>
    public void FailBeforeAttach(Exception exception)
    {
        MarkCompleted();
        taskCompletionSource.TrySetException(exception);
        Dispose();
    }

    /// <summary>
    /// Marks the flight as complete and prevents additional callers from joining it.
    /// </summary>
    public void MarkCompleted()
    {
        if (Interlocked.Exchange(ref completedOrAllCallersCanceled, 1) == 0)
            DisposeRegistrations();
    }

    /// <summary>
    /// Wraps the shared task with the caller's own CancellationToken and registers
    /// reference-counted cancellation. Pass null for <paramref name="taskResultType"/>
    /// for non-generic Task return types.
    /// </summary>
    /// <param name="taskResultType">The generic task result type, or <see langword="null"/> for a non-generic task.</param>
    /// <param name="callerToken">The token that cancels only this caller's returned task.</param>
    /// <param name="onAllCancelled">The callback invoked when every active caller has canceled.</param>
    /// <returns>A task that represents the shared outcome or this caller's cancellation.</returns>
    public Task WrapForCaller(Type? taskResultType, CancellationToken callerToken, Action onAllCancelled)
    {
        var sharedTask = GetOrAwaitSharedTask(taskResultType);

        if (!callerToken.CanBeCanceled)
            return sharedTask;

        // Per-caller guard so the ref count can never be decremented twice
        var decremented = 0;

        // Register invokes the callback synchronously if callerToken is already cancelled
        var registration = callerToken.Register(
            state => ((Action)state!)(),
            () =>
            {
                if (Interlocked.Exchange(ref decremented, 1) == 0)
                    OnCallerCancelled(onAllCancelled);
            },
            useSynchronizationContext: false);

        registrations.Add(registration);

        // Cancels ONLY this caller's returned Task, leaving sharedTask running
        return taskResultType == null
            ? sharedTask.WaitAsync(callerToken)
            : WrapGenericWaitAsync(sharedTask, taskResultType, callerToken);
    }

    /// <summary>
    /// Releases the flight's cancellation registrations and cancellation source.
    /// </summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;

        DisposeRegistrations();
        flightCancellationTokenSource.Dispose();
    }
    
    private void OnCallerCancelled(Action onAllCancelled)
    {
        if (Volatile.Read(ref completedOrAllCallersCanceled) != 0)
            return;

        if (Interlocked.Decrement(ref activeCallers) != 0)
            return;
        
        if (Interlocked.Exchange(ref completedOrAllCallersCanceled, 1) != 0)
            return;
        
        onAllCancelled();
        flightCancellationTokenSource.Cancel();
        DisposeRegistrations();
    }

    private Task GetOrAwaitSharedTask(Type? taskResultType)
    {
        var ready = attachedTask;
        if (ready != null)
            return ready;

        if (taskResultType == null)
            return taskCompletionSource.Task.Unwrap();

        var unwrapper = GenericUnwrapCache.GetOrAdd(taskResultType, CreateGenericUnwrapper);
        return unwrapper(taskCompletionSource.Task);
    }

    private void DisposeRegistrations()
    {
        while (registrations.TryTake(out var reg))
            reg.Dispose();
    }
    
    private static Task<T> WaitAsyncGeneric<T>(Task sharedTask, CancellationToken ct) => ((Task<T>)sharedTask).WaitAsync(ct);
    private static Task CreateCompletedTask<T>(object? result) => Task.FromResult((T)result!);
    
    private static readonly MethodInfo UnwrapGenericMethod =
        typeof(AsyncFlight).GetMethod(nameof(UnwrapGeneric), BindingFlags.NonPublic | BindingFlags.Static)!;

    private static readonly MethodInfo WaitAsyncGenericMethod =
        typeof(AsyncFlight).GetMethod(nameof(WaitAsyncGeneric), BindingFlags.NonPublic | BindingFlags.Static)!;

    private static readonly MethodInfo CreateCompletedTaskMethod =
        typeof(AsyncFlight).GetMethod(nameof(CreateCompletedTask), BindingFlags.NonPublic | BindingFlags.Static)!;

    private static Func<Task<Task>, Task> CreateGenericUnwrapper(Type resultType)
        => (Func<Task<Task>, Task>)UnwrapGenericMethod
            .MakeGenericMethod(resultType)
            .CreateDelegate(typeof(Func<Task<Task>, Task>));

    private static Task WrapGenericWaitAsync(Task sharedTask, Type resultType, CancellationToken ct) => GenericWaitAsyncCache.GetOrAdd(resultType, t =>
        (Func<Task, CancellationToken, Task>)WaitAsyncGenericMethod
            .MakeGenericMethod(t)
            .CreateDelegate(typeof(Func<Task, CancellationToken, Task>)))(sharedTask, ct);

    private static Func<object?, Task> CreateCompletedTaskFactory(Type resultType) => (Func<object?, Task>)CreateCompletedTaskMethod
        .MakeGenericMethod(resultType)
        .CreateDelegate(typeof(Func<object?, Task>));
    
    private static async Task<T> UnwrapGeneric<T>(Task<Task> taskSource)
    {
        var inner = (Task<T>)await taskSource.ConfigureAwait(false);
        return await inner.ConfigureAwait(false);
    }
}
