using System.Collections.Concurrent;
using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Attributes.Cache;
using SimpleBitware.AspectNet.Attributes.Extensions;

namespace SimpleBitware.AspectNet.Attributes.SingleFlight;

/// <summary>
/// Handles the aspect lifecycle for callers sharing an asynchronous flight.
/// </summary>
/// <param name="memberExecutionReference">The key identifying equivalent method invocations.</param>
/// <param name="taskResultType">The result type for a generic task, or <see langword="null"/> for other return types.</param>
/// <param name="callerCancellationToken">The current caller's cancellation token.</param>
/// <param name="cancellationTokenParamName">The name of the method parameter that receives the shared execution token, if present.</param>
public sealed class AsyncFlightHandler(
    MemberExecutionReference memberExecutionReference,
    Type? taskResultType,
    CancellationToken callerCancellationToken,
    string? cancellationTokenParamName) : ISingleFlightHandler
{
    private static readonly ConcurrentDictionary<MemberExecutionReference, AsyncFlight> InFlight = new();

    private readonly CancellationToken callerCancellationToken = callerCancellationToken;
    private AsyncFlight? activeFlight;
    private bool isLeader;

    /// <inheritdoc cref="ISingleFlightHandler.OnEntry"/>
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
            var activeInFlight = InFlight.GetOrAdd(memberExecutionReference, candidate);

            if (!ReferenceEquals(activeInFlight, candidate))
            {
                if (!activeInFlight.TryJoin())
                    continue;

                var followerTask = activeInFlight.WrapForCaller(
                    taskResultType,
                    callerCancellationToken,
                    () => InFlight.TryRemoveWhenMatch(memberExecutionReference, activeInFlight));

                context.ReturnValue = followerTask;
                context.SkipMethodExecution = true;
                return;
            }

            isLeader = true;
            activeFlight = candidate;

            // Swap leader's CancellationToken argument with the flight's decoupled token
            if (cancellationTokenParamName != null)
                context.Parameters[cancellationTokenParamName] = new AspectNetParameterInfo(typeof(CancellationToken), candidate.ExecutionToken);

            return;
        }
    }

    /// <inheritdoc cref="ISingleFlightHandler.OnSuccess"/>
    public void OnSuccess(AspectNetAttributeContext context)
    {
        if (!isLeader || activeFlight == null)
            return;

        var asyncFlight = activeFlight;
        asyncFlight.AttachResult(taskResultType, context.ReturnValue);
        asyncFlight.MarkCompleted();
        InFlight.TryRemoveWhenMatch(memberExecutionReference, activeFlight);
        asyncFlight.Dispose();
        isLeader = false;
    }

    /// <inheritdoc cref="ISingleFlightHandler.OnException"/>
    public void OnException(AspectNetAttributeContext context)
    {
        if (!isLeader || activeFlight == null || context.Exception == null)
            return;

        InFlight.TryRemoveWhenMatch(memberExecutionReference, activeFlight);
        activeFlight.FailBeforeAttach(context.Exception);
        isLeader = false;
    }

    /// <inheritdoc cref="ISingleFlightHandler.OnExit"/>
    public void OnExit(AspectNetAttributeContext context)
    {
        // Defensive cleanup in case a leader exits without hitting OnSuccess or OnException
        if (!isLeader || activeFlight == null)
            return;

        var fallbackError = new InvalidOperationException($"SingleFlight leader for '{memberExecutionReference}' and hash '{memberExecutionReference.GetHashCode()}' exited without completing.");

        InFlight.TryRemoveWhenMatch(memberExecutionReference, activeFlight);
        activeFlight.FailBeforeAttach(fallbackError);
        isLeader = false;
    }
}

