using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Attributes.Extensions;

namespace SimpleBitware.AspectNet.Attributes.SingleFlight;

internal sealed class SyncFlightHandler(string flightKey, CancellationToken cancellationToken) : ISingleFlightHandler
{
    private static readonly ConcurrentDictionary<string, SyncFlight> InFlight = new();

    private readonly string flightKey = flightKey ?? throw new ArgumentNullException(nameof(flightKey));
    private SyncFlight? activeFlight;
    private bool isLeader;

    public void OnEntry(AspectNetAttributeContext context)
    {
        var candidate = new SyncFlight();
        var active = InFlight.GetOrAdd(flightKey, candidate);

        if (!ReferenceEquals(active, candidate))
        {
            var syncOutcome = active.WaitForOutcome(cancellationToken);
            if (syncOutcome.IsFaulted)
            {
                context.SkipMethodExecution = true;
                ExceptionDispatchInfo.Capture(syncOutcome.Exception!).Throw();
            }

            context.ReturnValue = syncOutcome.Value;
            context.SkipMethodExecution = true;
            return;
        }

        isLeader = true;
        activeFlight = candidate;
    }

    public void OnSuccess(AspectNetAttributeContext context)
    {
        if (!isLeader || activeFlight == null)
            return;

        InFlight.TryRemoveWhenMatch(flightKey, activeFlight);
        activeFlight.CompleteWithValue(context.ReturnValue);
        isLeader = false;
    }

    public void OnException(AspectNetAttributeContext context)
    {
        if (!isLeader || activeFlight == null || context.Exception == null)
            return;

        InFlight.TryRemoveWhenMatch(flightKey, activeFlight);
        activeFlight.CompleteWithException(context.Exception);
        isLeader = false;
    }

    public void OnExit(AspectNetAttributeContext context)
    {
        // Defensive cleanup in case a leader exits without hitting OnSuccess or OnException
        if (!isLeader || activeFlight == null)
            return;

        var fallbackError = new InvalidOperationException($"SingleFlight leader for '{flightKey}' exited without completing.");

        InFlight.TryRemoveWhenMatch(flightKey, activeFlight);
        activeFlight.CompleteWithException(fallbackError);
        isLeader = false;
    }
}
