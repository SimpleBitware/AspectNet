using System.Collections.Concurrent;
using System.Reflection;
using Mono.Cecil;

namespace SimpleBitware.AspectNet.Cecil.Runtime;

/// <summary>
/// Provides a caching layer for Mono.Cecil operations to improve performance during aspect weaving.
/// </summary>
/// <remarks>
/// This class caches type definitions, type references, method references, and inheritance relationships.
/// </remarks>
internal class ModuleCache(ModuleDefinition module)
{
    private readonly ConcurrentDictionary<string, TypeDefinition> typeDefinitions = new();
    private readonly ConcurrentDictionary<string, TypeReference> typeReferences = new();
    private readonly ConcurrentDictionary<string, MethodReference> methodReferences = new();
    private readonly ConcurrentDictionary<RuntimeMethodHandle, MethodReference> methodBaseReferences = new();
    private readonly ConcurrentDictionary<string, bool> aspectCache = new();
    private readonly ConcurrentDictionary<string, bool> inheritanceCache = new();
    private AspectContextReferences? contextReferences;

    public ModuleDefinition Module { get; } = module ?? throw new ArgumentNullException(nameof(module));

    /// <summary>
    /// Gets the context property references shared by methods in this module.
    /// </summary>
    public AspectContextReferences ContextReferences =>
        LazyInitializer.EnsureInitialized(ref contextReferences, () => new AspectContextReferences(this))!;

    /// <summary>
    /// Gets all cached items.
    /// </summary>
    /// <returns>An array containing all cached items.</returns>
    public string[] GetCachedItems()
    {
        return typeDefinitions.Keys
            .Concat(typeReferences.Keys)
            .Concat(methodReferences.Keys)
            .Concat(methodBaseReferences.Values.Select(x => x.FullName))
            .Concat(aspectCache.Keys)
            .Concat(inheritanceCache.Keys)
            .ToArray();
    }

    /// <summary>
    /// Resolves a type reference to its type definition with caching.
    /// </summary>
    /// <param name="typeReference">The type reference to resolve.</param>
    /// <returns>The resolved type definition.</returns>
    /// <exception cref="ArgumentException">Thrown when the type definition cannot be resolved.</exception>
    public TypeDefinition Resolve(TypeReference typeReference)
    {
        if (typeDefinitions.TryGetValue(typeReference.FullName, out var cached))
            return cached;

        var resolvedTypeDefinition = typeReference.Resolve();
        if (resolvedTypeDefinition != null)
            typeDefinitions[typeReference.FullName] = resolvedTypeDefinition;

        return resolvedTypeDefinition ?? throw new ArgumentException($"TypeDefinition not found for {typeReference.FullName}");
    }

    /// <summary>
    /// Imports a .NET type as a type reference, with caching.
    /// </summary>
    /// <param name="type">The .NET type to import.</param>
    /// <returns>The imported type reference.</returns>
    /// <exception cref="ArgumentException">Thrown when the type reference cannot be imported.</exception>
    public TypeReference ImportReference(Type type)
    {
        if (typeReferences.TryGetValue(type.FullName, out var cached))
            return cached;

        var importedTypeReference = Module.ImportReference(type);
        if (importedTypeReference != null)
            typeReferences.TryAdd(importedTypeReference.FullName, importedTypeReference);

        return importedTypeReference ?? throw new ArgumentException($"TypeReference not found for {type.FullName}");
    }

    /// <summary>
    /// Imports a type reference with caching.
    /// </summary>
    /// <param name="typeReference">The type reference to import.</param>
    /// <returns>The imported type reference.</returns>
    /// <exception cref="ArgumentException">Thrown when the type reference cannot be imported.</exception>
    public TypeReference ImportReference(TypeReference typeReference)
    {
        if (typeReferences.TryGetValue(typeReference.FullName, out var cached))
            return cached;

        var importedTypeReference = Module.ImportReference(typeReference);
        if (importedTypeReference != null)
            typeReferences.TryAdd(importedTypeReference.FullName, importedTypeReference);

        return importedTypeReference ?? throw new ArgumentException($"TypeReference not found for {typeReference.FullName}");
    }

    /// <summary>
    /// Imports a method base as a method reference.
    /// </summary>
    /// <param name="method">The method base to import, or null.</param>
    /// <returns>The imported method reference.</returns>
    /// <exception cref="ArgumentException">Thrown when the method reference cannot be imported.</exception>
    public MethodReference ImportReference(MethodBase method)
    {
        if (methodBaseReferences.TryGetValue(method.MethodHandle, out var cached))
            return cached;

        var importedMethodReference = Module.ImportReference(method);
        if (importedMethodReference != null)
            methodBaseReferences.TryAdd(method.MethodHandle, importedMethodReference);

        return importedMethodReference ?? throw new ArgumentException($"MethodReference not found for {method.Name} in class {method.DeclaringType?.FullName ?? "unknown"}");
    }

    /// <summary>
    /// Imports a method definition into the target module.
    /// </summary>
    /// <param name="methodDefinition">The method definition.</param>
    /// <returns>The imported method reference.</returns>
    public MethodReference ImportReference(MethodDefinition methodDefinition)
    {
        var key = methodDefinition.FullName;
        if (methodReferences.TryGetValue(key, out var cachedMethodReference))
            return cachedMethodReference;

        var methodReference = Module.ImportReference(methodDefinition);
        methodReferences.TryAdd(key, methodReference);

        return methodReference;
    }

    /// <summary>
    /// Imports a method reference (including generic instance methods) into the target module with caching.
    /// </summary>
    /// <param name="methodReference">The method reference to import.</param>
    /// <returns>The imported method reference.</returns>
    public MethodReference ImportReference(MethodReference methodReference)
    {
        if (methodReference is null)
            throw new ArgumentNullException(nameof(methodReference));

        var key = methodReference.FullName;
        if (methodReferences.TryGetValue(key, out var cachedMethodReference))
            return cachedMethodReference;

        var imported = Module.ImportReference(methodReference);
        if (imported != null)
            methodReferences.TryAdd(key, imported);

        return imported ?? throw new ArgumentException($"MethodReference not found for {methodReference.FullName}");
    }


    /// <summary>
    /// Imports a method reference from a type definition by name and parameter count.
    /// </summary>
    /// <param name="typeDefinition">The type definition containing the method.</param>
    /// <param name="name">The name of the method.</param>
    /// <param name="paramCount">The number of parameters the method should have.</param>
    /// <returns>The imported method reference.</returns>
    public MethodReference ImportReference(TypeDefinition typeDefinition, string name, int paramCount)
    {
        var key = $"{typeDefinition.FullName}:{name}({paramCount})";
        if (methodReferences.TryGetValue(key, out var cachedMethodReference))
            return cachedMethodReference;

        var method = typeDefinition.Methods.FirstOrDefault(m => m.Name == name && m.Parameters.Count == paramCount);

        var methodReference = (method == null && typeDefinition.BaseType != null)
            ? ImportReference(Resolve(typeDefinition.BaseType), name, paramCount)
            : Module.ImportReference(method);

        methodReferences.TryAdd(key, methodReference);
        return methodReference;
    }

    /// <summary>
    /// Determines whether a type reference represents an aspect type, with caching.
    /// </summary>
    /// <param name="typeReference">The type reference to check.</param>
    /// <param name="baseType">The base aspect type to check inheritance against.</param>
    /// <returns><c>true</c> if the type inherits from the base aspect type; otherwise, <c>false</c>.</returns>
    public bool IsAspect(TypeReference typeReference, TypeDefinition baseType)
    {
        var fullName = typeReference.FullName;
        if (aspectCache.TryGetValue(fullName, out var result))
            return result;

        result = InheritsFrom(Resolve(typeReference), baseType);
        aspectCache.TryAdd(fullName, result);

        return result;
    }

    /// <summary>
    /// Determines whether a type definition inherits from a base type, with caching.
    /// </summary>
    /// <param name="type">The type definition to check.</param>
    /// <param name="baseType">The base type to check inheritance against.</param>
    /// <returns><c>true</c> if the type inherits from the base type; otherwise, <c>false</c>.</returns>
    private bool InheritsFrom(TypeDefinition? type, TypeDefinition baseType)
    {
        if (type == null)
            return false;

        if (type.FullName == baseType.FullName)
            return true;

        if (inheritanceCache.TryGetValue(type.FullName, out var result))
            return result;

        if (type.Interfaces.Any(i => i.InterfaceType.FullName == baseType.FullName || InheritsFrom(Resolve(i.InterfaceType), baseType)))
        {
            inheritanceCache.TryAdd(type.FullName, true);
            return true;
        }

        try
        {
            var resolvedBase = Resolve(type.BaseType);
            result = InheritsFrom(resolvedBase, baseType);
        }
        catch
        {
            result = false;
        }

        inheritanceCache.TryAdd(type.FullName, result);
        return result;
    }
}
