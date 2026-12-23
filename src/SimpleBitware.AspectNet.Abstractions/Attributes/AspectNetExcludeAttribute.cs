namespace SimpleBitware.AspectNet.Abstractions.Attributes;

/// <summary>
/// Excludes a class, method, property, or constructor from AspectNet weaving.
/// </summary>
/// <remarks>Aspect transformations are not applied to the decorated member.</remarks>
/// <example>
/// <code>
/// [AspectNetExclude]
/// public class GeneratedType { }
/// </code>
/// </example>
[AttributeUsage( AttributeTargets.Class | AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Constructor)]
public sealed class AspectNetExcludeAttribute : Attribute { }
