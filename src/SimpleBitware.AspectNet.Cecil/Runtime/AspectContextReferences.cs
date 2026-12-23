using System.Reflection;
using Mono.Cecil;
using SimpleBitware.AspectNet.Abstractions.Attributes;

namespace SimpleBitware.AspectNet.Cecil.Runtime;

/// <summary>
/// Provides method references for AspectNetAttributeContext properties.
/// </summary>
/// <remarks>
/// This class imports and caches method references for the getter and setter methods
/// of AspectNetAttributeContext properties to avoid repeated imports during IL weaving.
/// </remarks>
internal class AspectContextReferences(ModuleCache moduleCache)
{
    private static PropertyInfo GetContextProperty(string propertyName) =>
        typeof(AspectNetAttributeContext).GetProperty(propertyName)
        ?? throw new InvalidOperationException($"Property {propertyName} not found on {nameof(AspectNetAttributeContext)}.");

    /// <summary>
    /// Gets the method reference for the MemberName property setter.
    /// </summary>
    public MethodReference NameSetMethod { get; } = moduleCache.ImportReference(GetContextProperty(nameof(AspectNetAttributeContext.MemberName)).SetMethod!);

    /// <summary>
    /// Gets the method reference for the Instance property setter.
    /// </summary>
    public MethodReference InstanceSetMethod { get; } = moduleCache.ImportReference(GetContextProperty(nameof(AspectNetAttributeContext.Instance)).SetMethod!);

    /// <summary>
    /// Gets the method reference for the ClassType property setter.
    /// </summary>
    public MethodReference ClassTypeSetMethod { get; } = moduleCache.ImportReference(GetContextProperty(nameof(AspectNetAttributeContext.ClassType)).SetMethod!);

    /// <summary>
    /// Gets the method reference for the ReturnType property setter.
    /// </summary>
    public MethodReference ReturnTypeSetMethod { get; } = moduleCache.ImportReference(GetContextProperty(nameof(AspectNetAttributeContext.ReturnType)).SetMethod!);

    /// <summary>
    /// Gets the method reference for the Parameters property getter.
    /// </summary>
    public MethodReference ParametersGetMethod { get; } = moduleCache.ImportReference(GetContextProperty(nameof(AspectNetAttributeContext.Parameters)).GetMethod!);

    /// <summary>
    /// Gets the method reference for the Exception property getter.
    /// </summary>
    public MethodReference ExceptionGetMethod { get; } = moduleCache.ImportReference(GetContextProperty(nameof(AspectNetAttributeContext.Exception)).GetMethod!);

    /// <summary>
    /// Gets the method reference for the Exception property setter.
    /// </summary>
    public MethodReference ExceptionSetMethod { get; } = moduleCache.ImportReference(GetContextProperty(nameof(AspectNetAttributeContext.Exception)).SetMethod!);

    /// <summary>
    /// Gets the method reference for the ReturnValue property getter.
    /// </summary>
    public MethodReference ReturnValueGetMethod { get; } = moduleCache.ImportReference(GetContextProperty(nameof(AspectNetAttributeContext.ReturnValue)).GetMethod!);

    /// <summary>
    /// Gets the method reference for the ReturnValue property setter.
    /// </summary>
    public MethodReference ReturnValueSetMethod { get; } = moduleCache.ImportReference(GetContextProperty(nameof(AspectNetAttributeContext.ReturnValue)).SetMethod!);

    /// <summary>
    /// Gets the method reference for the SkipMethodExecution property getter.
    /// </summary>
    public MethodReference SkipMethodExecutionGetMethod { get; } = moduleCache.ImportReference(GetContextProperty(nameof(AspectNetAttributeContext.SkipMethodExecution)).GetMethod!);
}
