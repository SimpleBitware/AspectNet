using System.Collections.Concurrent;
using SimpleBitware.AspectNet.Abstractions.Attributes;

namespace SimpleBitware.AspectNet.Attributes.SingleFlight;

internal sealed class AsyncFlightHandler : ISingleFlightHandler
{
    private static readonly ConcurrentDictionary<string, AsyncFlight> InFlight = new();

    private readonly string flightKey;
    private readonly Type? taskResultType;
    private readonly CancellationToken callerCancellationToken;
    private readonly string? cancellationTokenParamName;
    private AsyncFlight? activeFlight;
    private bool isLeader;

    public AsyncFlightHandler(
        string flightKey,
        Type? taskResultType,
        CancellationToken callerCancellationToken,
        string? cancellationTokenParamName)
    {
        this.flightKey = flightKey;
        this.taskResultType = taskResultType;
        this.callerCancellationToken = callerCancellationToken;
        this.cancellationTokenParamName = cancellationTokenParamName;
    }

    public void OnEntry(AspectNetAttributeContext context)
    {
        if (callerCancellationToken.IsCancellationRequested)
        {
            context.SkipMethodExecution = true;
            throw new OperationCanceledException(callerCancellationToken);
        }

        while (true)
        {
            var candidate = new AsyncFlight();
            var activeInFlight = InFlight.GetOrAdd(flightKey, candidate);

            if (!ReferenceEquals(activeInFlight, candidate))
            {
                if (!activeInFlight.TryJoin())
                    continue;

                string key = flightKey;
                Task followerTask = activeInFlight.WrapForCaller(
                    taskResultType,
                    callerCancellationToken,
                    () => RemoveFlight(key, activeInFlight));

                context.ReturnValue = followerTask;
                context.SkipMethodExecution = true;
                return;
            }

            isLeader = true;
            activeFlight = candidate;

            // Swap leader's CancellationToken argument with the flight's decoupled token
            if (cancellationTokenParamName != null)
                context.Parameters[cancellationTokenParamName] = candidate.ExecutionToken;

            return;
        }
    }

    public void OnSuccess(AspectNetAttributeContext context)
    {
        if (!isLeader || activeFlight == null)
            return;

        AsyncFlight asyncFlight = activeFlight;
        string key = flightKey;

        asyncFlight.AttachResult(taskResultType, context.ReturnValue);
        asyncFlight.MarkCompleted();
        RemoveFlight(key, asyncFlight);
        asyncFlight.Dispose();
        isLeader = false;
    }

    public void OnException(AspectNetAttributeContext context)
    {
        if (!isLeader || activeFlight == null || context.Exception == null)
            return;

        RemoveFlight(flightKey, activeFlight);
        activeFlight.FailBeforeAttach(context.Exception);
        isLeader = false;
    }

    public void OnExit(AspectNetAttributeContext context)
    {
        // Defensive cleanup in case a leader exits without hitting OnSuccess or OnException
        if (!isLeader || activeFlight == null)
            return;

        var fallbackError = new InvalidOperationException($"SingleFlight leader for '{flightKey}' exited without completing.");

        RemoveFlight(flightKey, activeFlight);
        activeFlight.FailBeforeAttach(fallbackError);
        isLeader = false;
    }

    // Atomic key+value removal compatible with netstandard2.0
    private static void RemoveFlight(string key, AsyncFlight flight)
        => ((ICollection<KeyValuePair<string, AsyncFlight>>)InFlight)
            .Remove(new KeyValuePair<string, AsyncFlight>(key, flight));
}

