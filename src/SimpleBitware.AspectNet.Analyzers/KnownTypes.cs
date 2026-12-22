using Microsoft.CodeAnalysis;

namespace SimpleBitware.AspectNet.Analyzers;

public sealed class KnownTypes
{
    public INamedTypeSymbol TargetAttribute { get; }
    public INamedTypeSymbol? Task { get; }
    public INamedTypeSymbol? ValueTask { get; }
    public INamedTypeSymbol? ValueTaskOfT { get; }
    public INamedTypeSymbol? IAsyncEnumerableOfT { get; }
    public INamedTypeSymbol? IEnumeratorOfT { get; }
    public INamedTypeSymbol? IAsyncEnumeratorOfT { get; }
    public INamedTypeSymbol? IDisposable { get; }
    public INamedTypeSymbol? IAsyncDisposable { get; }
    public INamedTypeSymbol? TaskOfT { get; }


    private KnownTypes(
        INamedTypeSymbol targetAttribute,
        INamedTypeSymbol? task,
        INamedTypeSymbol? taskOfT,
        INamedTypeSymbol? valueTask,
        INamedTypeSymbol? valueTaskOfT,
        INamedTypeSymbol? iAsyncEnumerableOfT,
        INamedTypeSymbol? iEnumeratorOfT,
        INamedTypeSymbol? iAsyncEnumeratorOfT,
        INamedTypeSymbol? iDisposable,
        INamedTypeSymbol? iAsyncDisposable)
    {
        TargetAttribute = targetAttribute;
        Task = task;
        TaskOfT = taskOfT;
        ValueTask = valueTask;
        ValueTaskOfT = valueTaskOfT;
        IAsyncEnumerableOfT = iAsyncEnumerableOfT;
        IEnumeratorOfT = iEnumeratorOfT;
        IAsyncEnumeratorOfT = iAsyncEnumeratorOfT;
        IDisposable = iDisposable;
        IAsyncDisposable = iAsyncDisposable;
    }

    public static KnownTypes Create(Compilation compilation, INamedTypeSymbol targetAttribute)
        => new(
            targetAttribute,
            compilation.GetTypeByMetadataName("System.Threading.Tasks.Task"),
            compilation.GetTypeByMetadataName("System.Threading.Tasks.Task`1"),
            compilation.GetTypeByMetadataName("System.Threading.Tasks.ValueTask"),
            compilation.GetTypeByMetadataName("System.Threading.Tasks.ValueTask`1"),
            compilation.GetTypeByMetadataName("System.Collections.Generic.IAsyncEnumerable`1"),
            compilation.GetTypeByMetadataName("System.Collections.Generic.IEnumerator`1"),
            compilation.GetTypeByMetadataName("System.Collections.Generic.IAsyncEnumerator`1"),
            compilation.GetTypeByMetadataName("System.IDisposable"),
            compilation.GetTypeByMetadataName("System.IAsyncDisposable"));

    public bool IsTargetAttribute(INamedTypeSymbol? attributeClass)
        => attributeClass is not null && SymbolEqualityComparer.Default.Equals(attributeClass, TargetAttribute);

    public static bool IsExactMatch(ITypeSymbol type, INamedTypeSymbol? target)
        => target is not null && SymbolEqualityComparer.Default.Equals(type, target);

    public static bool IsConstructedFrom(ITypeSymbol type, INamedTypeSymbol? openGeneric)
        => openGeneric is not null
           && type is INamedTypeSymbol { IsGenericType: true } named
           && SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, openGeneric);

    public static bool Implements(ITypeSymbol type, INamedTypeSymbol? @interface)
        => @interface is not null
           && (SymbolEqualityComparer.Default.Equals(type, @interface) || type.AllInterfaces.Any(i => SymbolEqualityComparer.Default.Equals(i, @interface)));
}

