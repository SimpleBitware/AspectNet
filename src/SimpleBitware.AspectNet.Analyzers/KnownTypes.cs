using Microsoft.CodeAnalysis;

namespace SimpleBitware.AspectNet.Analyzers;

/// <summary>
/// Stores commonly used Roslyn symbols for aspect attributes and their supported return types.
/// </summary>
public sealed class KnownTypes
{
    /// <summary>
    /// Gets the target member attribute type.
    /// </summary>
    public INamedTypeSymbol TargetAttribute { get; }
    
    /// <summary>
    /// Gets the symbol for <see cref="System.Threading.Tasks.Task"/>.
    /// </summary>
    public INamedTypeSymbol? Task { get; }
    
    /// <summary>
    /// Gets the symbol for <see cref="System.Threading.Tasks.ValueTask"/>.
    /// </summary>
    public INamedTypeSymbol? ValueTask { get; }
    
    /// <summary>
    /// Gets the symbol for the open generic <see cref="System.Threading.Tasks.ValueTask{TResult}"/> type.
    /// </summary>
    public INamedTypeSymbol? ValueTaskOfT { get; }
    
    /// <summary>
    /// Gets the symbol for the open generic <c>System.Collections.Generic.IAsyncEnumerable&lt;T&gt;</c> type.
    /// </summary>
    public INamedTypeSymbol? IAsyncEnumerableOfT { get; }
    
    /// <summary>
    /// Gets the symbol for the open generic <see cref="System.Collections.Generic.IEnumerator{T}"/> type.
    /// </summary>
    public INamedTypeSymbol? IEnumeratorOfT { get; }
    
    /// <summary>
    /// Gets the symbol for the open generic <c>System.Collections.Generic.IAsyncEnumerator&lt;T&gt;</c> type.
    /// </summary>
    public INamedTypeSymbol? IAsyncEnumeratorOfT { get; }
    
    /// <summary>
    /// Gets the symbol for <see cref="System.IDisposable"/>.
    /// </summary>
    public INamedTypeSymbol? IDisposable { get; }
    
    /// <summary>
    /// Gets the symbol for <c>System.IAsyncDisposable</c>.
    /// </summary>
    public INamedTypeSymbol? IAsyncDisposable { get; }
    
    /// <summary>
    /// Gets the symbol for the open generic <see cref="System.Threading.Tasks.Task{TResult}"/> type.
    /// </summary>
    public INamedTypeSymbol? TaskOfT { get; }

    private KnownTypes(
        INamedTypeSymbol targetAttribute,
        INamedTypeSymbol? task,
        INamedTypeSymbol? taskOfT,
        INamedTypeSymbol? valueTask,
        INamedTypeSymbol? valueTaskOfT,
        INamedTypeSymbol? iEnumeratorOfT,
        INamedTypeSymbol? iDisposable,
        INamedTypeSymbol? iAsyncEnumerableOfT,
        INamedTypeSymbol? iAsyncEnumeratorOfT,
        INamedTypeSymbol? iAsyncDisposable)
    {
        TargetAttribute = targetAttribute;
        Task = task;
        TaskOfT = taskOfT;
        ValueTask = valueTask;
        ValueTaskOfT = valueTaskOfT;
        IEnumeratorOfT = iEnumeratorOfT;
        IDisposable = iDisposable;
        IAsyncEnumerableOfT = iAsyncEnumerableOfT;
        IAsyncEnumeratorOfT = iAsyncEnumeratorOfT;
        IAsyncDisposable = iAsyncDisposable;
    }

    /// <summary>
    /// Creates a collection of known type symbols for the target attribute and supported framework types.
    /// </summary>
    /// <param name="compilation">The compilation from which to resolve symbols.</param>
    /// <param name="targetAttribute">The target member attribute symbol.</param>
    /// <returns>A <see cref="KnownTypes"/> instance containing the resolved symbols.</returns>
    public static KnownTypes Create(Compilation compilation, INamedTypeSymbol targetAttribute)
        => new(
            targetAttribute,
            compilation.GetTypeByMetadataName(typeof(Task).FullName!),
            compilation.GetTypeByMetadataName(typeof(Task<>).FullName!),
            compilation.GetTypeByMetadataName(typeof(ValueTask).FullName!),
            compilation.GetTypeByMetadataName(typeof(ValueTask<>).FullName!),
            compilation.GetTypeByMetadataName(typeof(IEnumerator<>).FullName!),
            compilation.GetTypeByMetadataName(typeof(IDisposable).FullName!),
            //not part of netstandard2.0
            compilation.GetTypeByMetadataName("System.Collections.Generic.IAsyncEnumerable`1"),
            compilation.GetTypeByMetadataName("System.Collections.Generic.IAsyncEnumerator`1"),
            compilation.GetTypeByMetadataName("System.IAsyncDisposable"));

    /// <summary>Determines whether an attribute class is the configured target attribute.</summary>
    /// <param name="attributeClass">The attribute class to compare.</param>
    /// <returns><see langword="true"/> when the attribute class matches the target; otherwise <see langword="false"/>.</returns>
    public bool IsTargetAttribute(INamedTypeSymbol? attributeClass)
        => attributeClass is not null && SymbolEqualityComparer.Default.Equals(attributeClass, TargetAttribute);

    /// <summary>Determines whether a type exactly matches a target named type.</summary>
    /// <param name="type">The type to compare.</param>
    /// <param name="target">The target named type.</param>
    /// <returns><see langword="true"/> when the types match exactly; otherwise <see langword="false"/>.</returns>
    public static bool IsExactMatch(ITypeSymbol type, INamedTypeSymbol? target)
        => target is not null && SymbolEqualityComparer.Default.Equals(type, target);

    /// <summary>Determines whether a type is constructed from an open generic type.</summary>
    /// <param name="type">The constructed or open type to inspect.</param>
    /// <param name="openGeneric">The open generic target type.</param>
    /// <returns><see langword="true"/> when the type is constructed from the open generic; otherwise <see langword="false"/>.</returns>
    public static bool IsConstructedFrom(ITypeSymbol type, INamedTypeSymbol? openGeneric)
        => openGeneric is not null
           && type is INamedTypeSymbol { IsGenericType: true } named
           && SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, openGeneric);

    /// <summary>Determines whether a type is or implements a specified interface.</summary>
    /// <param name="type">The type to inspect.</param>
    /// <param name="interface">The interface type to find.</param>
    /// <returns><see langword="true"/> when the type is or implements the interface; otherwise <see langword="false"/>.</returns>
    public static bool Implements(ITypeSymbol type, INamedTypeSymbol? @interface)
        => @interface is not null
           && (SymbolEqualityComparer.Default.Equals(type, @interface) || type.AllInterfaces.Any(i => SymbolEqualityComparer.Default.Equals(i, @interface)));
}

