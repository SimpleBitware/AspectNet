namespace SimpleBitware.AspectNet.Abstractions.Attributes;

/// <summary>
/// Interface used by the weaver to identify AspectNet attributes.
/// </summary>
public interface IAspectNetAttribute
{
    /// <summary>
    /// Gets or sets the execution priority of the aspect.
    /// </summary>
    /// <remarks>Aspects with lower values execute first; equal values execute in declaration order.</remarks>
    int Priority { get; set; }
    
    /// <summary>
    /// Called before the decorated member executes.
    /// </summary>
    /// <remarks>Implement this method to perform pre-execution logic or to skip member execution.</remarks>
    /// <param name="context">The context containing information about the method execution.</param>
    void OnEntry(AspectNetAttributeContext context);
    
    /// <summary>
    /// Called after the decorated member completes successfully without throwing an exception.
    /// </summary>
    /// <remarks>Implement this method to perform post-success logic.</remarks>
    /// <param name="context">The context containing information about the method execution.</param>
    void OnSuccess(AspectNetAttributeContext context);
    
    /// <summary>
    /// Called after the decorated member completes, regardless of success or exception.
    /// </summary>
    /// <remarks>Implement this method to perform cleanup or finalization logic.</remarks>
    /// <param name="context">The context containing information about the method execution.</param>
    void OnExit(AspectNetAttributeContext context);
    
    /// <summary>
    /// Called when the decorated member throws an exception.
    /// </summary>
    /// <remarks>Implement this method to handle or suppress the exception through the supplied context.</remarks>
    /// <param name="context">The context containing information about the method execution and the thrown exception.</param>
    void OnException(AspectNetAttributeContext context);
}
