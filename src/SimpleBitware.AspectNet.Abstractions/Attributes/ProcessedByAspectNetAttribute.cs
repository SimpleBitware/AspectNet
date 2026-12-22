namespace SimpleBitware.AspectNet.Abstractions.Attributes;

/// <summary>
/// Marks a class or member that has been processed by AspectNet weaving.
/// </summary>
/// <remarks>This marker is added automatically when aspect transformations are applied.</remarks>
[AttributeUsage( AttributeTargets.Class | AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Constructor)]
public sealed class ProcessedByAspectNetAttribute : Attribute { }
