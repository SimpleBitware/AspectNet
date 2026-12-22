namespace SimpleBitware.AspectNet.Abstractions.Attributes;

/// <summary>
/// Base class for all AspectNet aspect attributes.
/// </summary>
/// <remarks>
/// Aspect attributes can be applied to classes, methods, properties, and constructors. Override the lifecycle
/// methods to implement behavior at different stages of an invocation.
/// Aspect attributes must have a public parameterless constructor. Only the public parameterless constructor is used by AspectNet.
/// To configure the aspect when applied to a class or member, use its public properties.
/// </remarks>
/// <example>
/// <code>
/// [AspectNet(Priority = 1)]
/// </code>
/// </example>
[AttributeUsage( AttributeTargets.Class | AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Constructor, AllowMultiple = true)]
public abstract class AbstractAspectNetAttribute : Attribute, IAspectNetAttribute
{
    /// <summary>
    /// Gets the service provider registered with <c>UseAspectNet</c>.
    /// </summary>
    /// <remarks>The provider is captured when the aspect instance is created.</remarks>
    /// <value>Defaults to <see langword="null"/> if no provider has been registered.</value>
    protected readonly IServiceProvider? ServiceProvider = AspectNetDependencyInjection.ServiceProvider;
    
    /// <summary>
    /// Gets or sets the execution priority.
    /// </summary>
    /// <remarks>
    /// Aspects with lower values execute first. Aspects with equal values execute in declaration order.
    /// </remarks>
    /// <value>Defaults to <see cref="int.MaxValue"/>.</value>
    public int Priority { get; set; } = int.MaxValue;

    /// <summary>
    /// Called before the decorated member executes.
    /// </summary>
    /// <remarks>Override this method to implement pre-execution logic or to skip member execution.</remarks>
    /// <param name="context">The context containing information about the member execution.</param>
    public virtual void OnEntry(AspectNetAttributeContext context)
    {
    }
    
    /// <summary>
    /// Called after the decorated method completes successfully without throwing an exception.
    /// </summary>
    /// <remarks>Override this method to implement post-success logic.</remarks>
    /// <param name="context">The context containing information about the member execution.</param>
    public virtual void OnSuccess(AspectNetAttributeContext context)
    {
    }

    /// <summary>
    /// Called after the decorated method completes, regardless of success or exception.
    /// </summary>
    /// <remarks>Override this method to implement cleanup or finalization logic.</remarks>
    /// <param name="context">The context containing information about the member execution.</param>
    public virtual void OnExit(AspectNetAttributeContext context)
    {
    }

    /// <summary>
    /// Called when the decorated method throws an exception.
    /// </summary>
    /// <remarks>Override this method to implement exception handling logic.</remarks>
    /// <param name="context">The context containing information about the member execution and the thrown exception.</param>
    public virtual void OnException(AspectNetAttributeContext context)
    {
    }
}
