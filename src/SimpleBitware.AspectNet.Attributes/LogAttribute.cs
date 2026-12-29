using Microsoft.Extensions.Logging;
using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Attributes.Logging;
using SimpleBitware.AspectNet.Attributes.Helpers;

namespace SimpleBitware.AspectNet.Attributes;

/// <summary>
/// Logs selected lifecycle events using the decorated class's logger.
/// </summary>
/// <remarks>
/// AspectNet must be configured with a service provider supplying an
/// <see cref="ILogger{TCategoryName}"/> for the decorated class.
/// </remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Constructor)]
public class LogAttribute : AbstractAspectNetAttribute
{
    private const string DefaultLogFormat = "{classFullName}.{memberName} executed";
    private LogEvents? events;

    /// <summary>Gets or sets the default log format.</summary>
    /// <value>Defaults to <c>{classFullName}.{memberName} executed</c>.</value>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    public static string DefaultFormat
    {
        get => field;
        set => field = value ?? throw new ArgumentNullException(nameof(value));
    } = DefaultLogFormat;

    /// <summary>Gets or sets the log format, overriding <see cref="DefaultFormat"/>.</summary>
    /// <remarks>
    /// Supports <c>{classFullName}</c>, <c>{className}</c>, <c>{memberName}</c> and parameter names.
    /// Parameter placeholders render only their values, using <c>null</c> for null values; for example,
    /// <c>id={id}</c> renders as <c>id=3</c>.
    /// Names are case-sensitive, built-in placeholders take precedence, and unknown placeholders remain unchanged.
    /// Selected parameter values are included as structured properties and may expose sensitive information.
    /// </remarks>
    /// <value>Defaults to <see langword="null"/>, which uses <see cref="DefaultFormat"/>.</value>
    public string? Format { get; set; }

    /// <summary>Gets or sets the default lifecycle events to log.</summary>
    /// <value>Defaults to entry, exception and exit.</value>
    public static LogEvents DefaultEvents { get; set; } = LogEvents.OnEntry | LogEvents.OnException | LogEvents.OnExit;

    /// <summary>Gets or sets the lifecycle events to log, overriding <see cref="DefaultEvents"/> when set.</summary>
    /// <value>Defaults to <see cref="DefaultEvents"/>.</value>
    public LogEvents Events
    {
        get => events ?? DefaultEvents;
        set => events = value;
    }

    /// <summary>Logs entry when enabled.</summary>
    /// <param name="context">The member invocation context.</param>
    public override void OnEntry(AspectNetAttributeContext context) => Log(context, LogEvents.OnEntry);

    /// <summary>Logs the exception when enabled.</summary>
    /// <param name="context">The member invocation context.</param>
    public override void OnException(AspectNetAttributeContext context) => Log(context, LogEvents.OnException);

    /// <summary>Logs exit when enabled, whether the member succeeded or threw.</summary>
    /// <param name="context">The member invocation context.</param>
    public override void OnExit(AspectNetAttributeContext context) => Log(context, LogEvents.OnExit);

    private void Log(AspectNetAttributeContext context, LogEvents logEvent)
    {
        if ((Events & logEvent) == 0)
            return;

        var exception = logEvent == LogEvents.OnException ? context.Exception : null;
        AspectLogFormatter.LogAspect(
            context, Format ?? DefaultFormat,
            logEvent == LogEvents.OnException ? LogLevel.Error : LogLevel.Information, 
            exception);
    }
}
