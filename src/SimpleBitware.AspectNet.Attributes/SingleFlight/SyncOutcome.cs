namespace SimpleBitware.AspectNet.Attributes.SingleFlight;

public sealed record SyncOutcome(object? Value, Exception? Exception, bool IsFaulted);
