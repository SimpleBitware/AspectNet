using System.Collections.Concurrent;
using System.Reflection;
using SimpleBitware.AspectNet.Attributes.Extensions;

namespace SimpleBitware.AspectNet.Attributes.SingleFlight;

internal sealed class AsyncFlight : IDisposable
{
    private readonly CancellationTokenSource flightCancellationTokenSource = new();
    private readonly TaskCompletionSource<Task> taskCompletionSource = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly ConcurrentBag<CancellationTokenRegistration> registrations = [];

    private volatile Task? attachedTask;
    private int activeCallers = 1; // Starts with the leader
    private int completedOrAllCallersCanceled;
    private int disposed;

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

    public void AttachResult(Type? taskResultType, object? result)
    {
        Task task = taskResultType == null
            ? Task.CompletedTask
            : CompletedTaskCache.GetOrAdd(taskResultType, CreateCompletedTaskFactory)(result);

        attachedTask = task;
        taskCompletionSource.TrySetResult(task);
    }

    public void FailBeforeAttach(Exception exception)
    {
        MarkCompleted();
        taskCompletionSource.TrySetException(exception);
        Dispose();
    }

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
    public Task WrapForCaller(Type? taskResultType, CancellationToken callerToken, Action onAllCancelled)
    {
        Task sharedTask = GetOrAwaitSharedTask(taskResultType);

        if (!callerToken.CanBeCanceled)
            return sharedTask;

        // Per-caller guard so the ref count can never be decremented twice
        int decremented = 0;

        void DecrementOnce()
        {
            if (Interlocked.Exchange(ref decremented, 1) == 0)
            {
                OnCallerCancelled(onAllCancelled);
            }
        }

        // Register invokes the callback synchronously if callerToken is already cancelled
        CancellationTokenRegistration registration = callerToken.Register(
            state => ((Action)state!)(),
            (Action)DecrementOnce,
            useSynchronizationContext: false);

        registrations.Add(registration);

        // Cancels ONLY this caller's returned Task, leaving sharedTask running
        return taskResultType == null
            ? sharedTask.WaitAsync(callerToken)
            : WrapGenericWaitAsync(sharedTask, taskResultType, callerToken);
    }

    private void OnCallerCancelled(Action onAllCancelled)
    {
        if (Volatile.Read(ref completedOrAllCallersCanceled) != 0)
            return;

        if (Interlocked.Decrement(ref activeCallers) == 0)
        {
            if (Interlocked.Exchange(ref completedOrAllCallersCanceled, 1) == 0)
            {
                onAllCancelled();
                flightCancellationTokenSource.Cancel();
                DisposeRegistrations();
                // _flightCts is disposed when the underlying Task finishes (in Dispose())
            }
        }
    }

    private Task GetOrAwaitSharedTask(Type? taskResultType)
    {
        Task? ready = attachedTask;
        if (ready != null)
            return ready;

        if (taskResultType == null)
            return taskCompletionSource.Task.Unwrap();

        Func<Task<Task>, Task> unwrapper = GenericUnwrapCache.GetOrAdd(taskResultType, CreateGenericUnwrapper);
        return unwrapper(taskCompletionSource.Task);
    }

    private void DisposeRegistrations()
    {
        while (registrations.TryTake(out CancellationTokenRegistration reg))
            reg.Dispose();
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;

        DisposeRegistrations();
        flightCancellationTokenSource.Dispose();
    }

    // --- Cached generic delegates (allocated once per T) ---

    private static readonly ConcurrentDictionary<Type, Func<Task<Task>, Task>> GenericUnwrapCache = new();

    private static readonly ConcurrentDictionary<Type, Func<Task, CancellationToken, Task>> GenericWaitAsyncCache = new();

    private static readonly ConcurrentDictionary<Type, Func<object?, Task>> CompletedTaskCache = new();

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

    private static Task WrapGenericWaitAsync(Task sharedTask, Type resultType, CancellationToken ct)
        => GenericWaitAsyncCache.GetOrAdd(resultType, t =>
            (Func<Task, CancellationToken, Task>)WaitAsyncGenericMethod
                .MakeGenericMethod(t)
                .CreateDelegate(typeof(Func<Task, CancellationToken, Task>)))(sharedTask, ct);

    private static Func<object?, Task> CreateCompletedTaskFactory(Type resultType)
        => (Func<object?, Task>)CreateCompletedTaskMethod
            .MakeGenericMethod(resultType)
            .CreateDelegate(typeof(Func<object?, Task>));

    private static Task CreateCompletedTask<T>(object? result)
        => Task.FromResult((T)result!);

    private static async Task<T> UnwrapGeneric<T>(Task<Task> taskSource)
    {
        var inner = (Task<T>)await taskSource.ConfigureAwait(false);
        return await inner.ConfigureAwait(false);
    }

    private static Task<T> WaitAsyncGeneric<T>(Task sharedTask, CancellationToken ct)
        => ((Task<T>)sharedTask).WaitAsync(ct);
}

