using SimpleBitware.AspectNet.Abstractions.Attributes;

namespace SimpleBitware.AspectNet.Aspects.SingleFlight.Runtime;

/// <summary>
/// Defines the lifecycle operations used to manage a synchronous or asynchronous single-flight call.
/// </summary>
internal interface ISingleFlightHandler
{
    /// <summary>
    /// Joins an existing flight or initializes a new leader flight.
    /// </summary>
    /// <param name="context">The context containing method metadata and parameters.</param>
    void OnEntry(AspectNetAttributeContext context);

    /// <summary>
    /// Completes the leader flight with its successful result.
    /// </summary>
    /// <param name="context">The context containing the leader's result.</param>
    void OnSuccess(AspectNetAttributeContext context);

    /// <summary>
    /// Completes the leader flight with its exception.
    /// </summary>
    /// <param name="context">The context containing the leader's exception.</param>
    void OnException(AspectNetAttributeContext context);

    /// <summary>
    /// Executes cleanup for a leader flight that did not complete successfully.
    /// Fails any remaining waiters if the leader exits without reporting an outcome.
    /// </summary>
    /// <param name="context">The context for the leader invocation.</param>
    void OnExit(AspectNetAttributeContext context);
}
