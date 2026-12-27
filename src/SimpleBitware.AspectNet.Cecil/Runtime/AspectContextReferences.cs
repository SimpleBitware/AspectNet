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

    private static PropertyInfo GetParameterProperty(string propertyName) =>
        typeof(AspectNetParameterInfo).GetProperty(propertyName)
        ?? throw new InvalidOperationException($"Property {propertyName} not found on {nameof(AspectNetParameterInfo)}.");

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
    /// Gets the method reference for the ParameterValue property getter.
    /// </summary>
    public MethodReference ParameterValueGetMethod { get; } = moduleCache.ImportReference(GetParameterProperty(nameof(AspectNetParameterInfo.ParameterValue)).GetGetMethod()!);

    /// <summary>
    /// Gets the method reference for the ParameterValue property setter.
    /// </summary>
    public MethodReference ParameterValueSetMethod { get; } = moduleCache.ImportReference(GetParameterProperty(nameof(AspectNetParameterInfo.ParameterValue)).GetSetMethod()!);

    /// <summary>
    /// Gets the imported AspectNetParameterInfo type reference.
    /// </summary>
    public TypeReference ParameterInfoType { get; } = moduleCache.ImportReference(typeof(AspectNetParameterInfo));

    /// <summary>
    /// Gets the method reference for the parameter dictionary indexer.
    /// </summary>
    public MethodReference ParameterDictionaryIndexerGetMethod { get; } = moduleCache.ImportReference(typeof(IDictionary<string, AspectNetParameterInfo>).GetProperty("Item")!.GetGetMethod()!);

    /// <summary>
    /// Gets the method reference for Type.GetTypeFromHandle.
    /// </summary>
    public MethodReference GetTypeFromHandleMethod { get; } = moduleCache.ImportReference(typeof(Type).GetMethod(nameof(Type.GetTypeFromHandle), [typeof(RuntimeTypeHandle)])!);
}
