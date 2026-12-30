using Microsoft.Extensions.Logging;
using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Aspects.Logging;
using SimpleBitware.AspectNet.Aspects.Logging.Runtime;
using SimpleBitware.AspectNet.Aspects.Logging.Helpers;

namespace SimpleBitware.AspectNet.Aspects;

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
    private LogEvents? events;

    /// <summary>Gets or sets the log format, overriding <see cref="LogDefaults.Format"/>.</summary>
    /// <remarks>
    /// Supports <c>{classFullName}</c>, <c>{className}</c>, <c>{memberName}</c> and parameter names.
    /// Parameter placeholders render only their values, using <c>null</c> for null values; for example,
    /// <c>id={id}</c> renders as <c>id=3</c>.
    /// Names are case-sensitive, built-in placeholders take precedence, and unknown placeholders remain unchanged.
    /// Selected parameter values are included as structured properties and may expose sensitive information.
    /// </remarks>
    /// <value>Defaults to <see langword="null"/>, which uses <see cref="LogDefaults.Format"/>.</value>
    public string? Format { get; set; }

    /// <summary>Gets or sets the lifecycle events to log, overriding <see cref="LogDefaults.Events"/> when set.</summary>
    /// <value>Defaults to <see cref="LogDefaults.Events"/>.</value>
    public LogEvents Events
    {
        get => events ?? LogDefaults.Events;
        set => events = value;
    }

    /// <summary>Logs entry when enabled.</summary>
    /// <param name="context">The member invocation context.</param>
    public override void OnEntry(AspectNetAttributeContext context) => Log(context, LogEvents.OnEntry);
    
    /// <summary>Logs successful completion when enabled.</summary>
    /// <param name="context">The member invocation context.</param>
    public override void OnSuccess(AspectNetAttributeContext context) => Log(context, LogEvents.OnSuccess);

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
        var activeFormat = Format ?? LogDefaults.Format;
        AspectLogFormatter.LogAspect(
            context, 
            activeFormat,
            logEvent == LogEvents.OnException ? LogLevel.Error : LogLevel.Information, 
            exception);
    }
}
