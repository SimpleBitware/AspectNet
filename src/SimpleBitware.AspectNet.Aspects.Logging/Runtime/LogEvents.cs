namespace SimpleBitware.AspectNet.Aspects.Logging.Runtime;

/// <summary>
/// Specifies which invocation lifecycle events are logged.
/// </summary>
[Flags]
public enum LogEvents
{
    /// <summary>
    /// No lifecycle events are logged.
    /// </summary>
    None = 0,
    /// <summary>
    /// Log before the member executes.
    /// </summary>
    OnEntry = 1,
    /// <summary>
    /// Log when the member successfully completes.
    /// </summary>
    OnSuccess = 2,
    /// <summary>
    /// Log after the member completes, including when it throws.
    /// </summary>
    OnExit = 4,
    /// <summary>
    /// Log when the member throws an exception.
    /// </summary>
    OnException = 8
}
