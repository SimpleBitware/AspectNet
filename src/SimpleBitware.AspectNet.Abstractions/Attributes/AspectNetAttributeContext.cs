using SimpleBitware.AspectNet.Abstractions.DependencyInjection;
using SimpleBitware.AspectNet.Abstractions.Extensions.DependencyInjection;

namespace SimpleBitware.AspectNet.Abstractions.Attributes;

/// <summary>
/// Provides context information for aspect method executions.
/// </summary>
/// <remarks>
/// Contains details about the current member invocation and allows an aspect to modify its return value,
/// exception, or execution.
/// Nested aspects receive separate contexts and data bags, while parameter information is shared.
/// </remarks>
public sealed class AspectNetAttributeContext
{
    /// <summary>
    /// Gets the service provider for this invocation context.
    /// </summary>
    /// <remarks>
    /// It returns the scoped service provider if registered with <see cref="ScopedServiceExtensions.UseWithAspectNet"/>
    /// otherwise falls back to the global provider when registered via <see cref="ServiceProviderExtensions.UseWithAspectNet"/>.
    /// </remarks>
    /// <value>Defaults to <see langword="null"/> if no provider has been registered.</value>
    public IServiceProvider? ServiceProvider => AspectNetDependencyInjection.Current;

    /// <summary>
    /// Gets the instance containing the decorated member.
    /// </summary>
    /// <remarks>This value is <see langword="null"/> when the decorated member is static.</remarks>
    /// <value>Defaults to <see langword="null"/>.</value>
    public object? Instance { get; init; }
    
    /// <summary>
    /// Gets the type containing the decorated member.
    /// </summary>
    public required Type ClassType { get; init; }
    
    /// <summary>
    /// Gets the name of the decorated method, property, or constructor.
    /// </summary>
    public required string MemberName { get; init; }
    
    /// <summary>
    /// Gets the return type of the decorated member.
    /// </summary>
    /// <remarks>This value is <see langword="null"/> for constructors and members that return <see langword="void"/>.</remarks>
    /// <value>Defaults to <see langword="null"/>.</value>
    public Type? ReturnType { get; init; }
    
    /// <summary>
    /// Gets the parameters, their declared types, and their values.
    /// </summary>
    /// <value>Defaults to an empty dictionary.</value>
    public Dictionary<string, AspectNetParameterInfo> Parameters { get; init; } = [];
    
    /// <summary>
    /// Gets or sets the exception associated with the decorated member.
    /// </summary>
    /// <remarks>
    /// Set this property to a different exception to replace the original exception, or to <see langword="null"/>
    /// to suppress it.
    /// </remarks>
    /// <value>Defaults to <see langword="null"/>.</value>
    public Exception? Exception { get; set; }
    
    /// <summary>
    /// Gets or sets the return value of the decorated member.
    /// </summary>
    /// <remarks>If this property is <see langword="null"/>, the member returns the default value of its return type.</remarks>
    /// <value>Defaults to <see langword="null"/>.</value>
    public object? ReturnValue { get; set; }
    
    /// <summary>
    /// Gets or sets a value indicating whether to skip the execution of the decorated member's body.
    /// </summary>
    /// <remarks>
    /// This property is effective only when set during <see cref="AbstractAspectNetAttribute.OnEntry"/>.
    /// When it is <see langword="true"/>, <see cref="ReturnValue"/> is used, or the member's default return value
    /// is returned when <see cref="ReturnValue"/> is <see langword="null"/>.
    /// </remarks>
    /// <value>Defaults to <see langword="false"/>.</value>
    public bool SkipMethodExecution { get; set; }
    
    /// <summary>
    /// Gets the data bag shared between this aspect's lifecycle calls for the same execution.
    /// </summary>
    /// <remarks>
    /// Use this collection to pass state between <see cref="AbstractAspectNetAttribute.OnEntry"/>,
    /// <see cref="AbstractAspectNetAttribute.OnSuccess"/>, <see cref="AbstractAspectNetAttribute.OnException"/>,
    /// and <see cref="AbstractAspectNetAttribute.OnExit"/>.
    /// </remarks>
    /// <value>Defaults to an empty dictionary.</value>
    public Dictionary<string, object?> Data { get; init; } = [];
}
