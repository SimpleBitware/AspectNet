using SimpleBitware.AspectNet.Aspects.Logging.Runtime;

namespace SimpleBitware.AspectNet.Aspects.Logging;

/// <summary>
/// Provides default settings for Log aspect.
/// </summary>
public static class LogDefaults
{
    private const string DefaultLogFormat = "{classFullName}.{memberName} executed";

    /// <summary>Gets or sets the default log format.</summary>
    /// <value>Defaults to <c>{classFullName}.{memberName} executed</c>.</value>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    public static string Format
    {
        get => field;
        set => field = value ?? throw new ArgumentNullException(nameof(value));
    } = DefaultLogFormat;

    /// <summary>Gets or sets the default lifecycle events to log.</summary>
    /// <value>Defaults to entry, success, exception and exit.</value>
    public static LogEvents Events { get; set; } = LogEvents.OnEntry | LogEvents.OnSuccess | LogEvents.OnException | LogEvents.OnExit;
}
