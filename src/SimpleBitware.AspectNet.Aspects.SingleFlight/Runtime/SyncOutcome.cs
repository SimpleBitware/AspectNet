namespace SimpleBitware.AspectNet.Aspects.SingleFlight.Runtime;

/// <summary>
/// Represents the value or exception produced by a synchronous flight.
/// </summary>
/// <param name="Value">The value produced by the leader, or <see langword="null"/> if the flight faulted.</param>
/// <param name="Exception">The leader's exception, or <see langword="null"/> if the flight succeeded.</param>
/// <param name="IsFaulted">Whether the flight completed with an exception.</param>
public sealed record SyncOutcome(object? Value, Exception? Exception, bool IsFaulted);
