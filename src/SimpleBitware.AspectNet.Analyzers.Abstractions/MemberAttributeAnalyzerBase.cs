using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using SimpleBitware.AspectNet.Analyzers.Extensions;

namespace SimpleBitware.AspectNet.Analyzers;

/// <summary>
/// Provides shared validation logic for analyzers that support member-level aspect attributes.
/// </summary>
public abstract class MemberAttributeAnalyzerBase : DiagnosticAnalyzer
{
    /// <summary>
    /// Gets the metadata name of the member attribute handled by the analyzer.
    /// </summary>
    protected abstract string TargetAttributeMetadataName { get; }
    
    /// <summary>
    /// Gets the diagnostic for unsupported member kinds.
    /// </summary>
    protected abstract DiagnosticDescriptor UnsupportedMemberKindRule { get; }
    
    /// <summary>
    /// Gets the diagnostic for unsupported return types.
    /// </summary>
    protected abstract DiagnosticDescriptor UnsupportedReturnTypeRule { get; }
    
    /// <summary>
    /// Gets the diagnostic for unsupported by-reference parameters.
    /// </summary>
    protected abstract DiagnosticDescriptor UnsupportedByRefParameterRule { get; }
    
    /// <summary>Gets the diagnostic for disposable return types.</summary>
    protected virtual DiagnosticDescriptor? DisposableReturnTypeRule => null;

    /// <summary>
    /// Gets whether <see cref="ValueTask{T}"/> return types are unsupported.
    /// </summary>
    protected virtual bool RejectValueTaskOfT => true;

    /// <summary>
    /// Gets all diagnostics that can be reported by the analyzer.
    /// </summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(
            UnsupportedMemberKindRule,
            UnsupportedReturnTypeRule,
            UnsupportedByRefParameterRule)
            .AddRange(DisposableReturnTypeRule is { } disposableRule
                ? ImmutableArray.Create(disposableRule)
                : ImmutableArray<DiagnosticDescriptor>.Empty);

    /// <summary>
    /// Registers symbol analysis actions for members decorated with the target attribute.
    /// </summary>
    /// <param name="context">The analysis context used to register callbacks.</param>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(startContext =>
        {
            var compilation = startContext.Compilation;
            var targetAttr = compilation.GetTypeByMetadataName(TargetAttributeMetadataName);

            if (targetAttr is null)
                return;

            var knownTypes = KnownTypes.Create(compilation, targetAttr);

            startContext.RegisterSymbolAction(
                symbolContext => AnalyzeMethod(symbolContext, knownTypes),
                SymbolKind.Method);

            startContext.RegisterSymbolAction(
                symbolContext => AnalyzeProperty(symbolContext, knownTypes),
                SymbolKind.Property);
        });
    }

    private void AnalyzeProperty(SymbolAnalysisContext context, KnownTypes knownTypes)
    {
        var property = (IPropertySymbol)context.Symbol;

        foreach (var attribute in property.GetAttributes().Where(x=> knownTypes.IsTargetAttribute(x.AttributeClass)))
        {
            var location = attribute.GetSourceCodeLocation(property, context.CancellationToken);
            if (property.GetMethod is null)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    UnsupportedMemberKindRule,
                    location,
                    knownTypes.TargetAttribute.Name,
                    "a write-only property"));
                continue;
            }

            ValidateReturnType(context, location, knownTypes.TargetAttribute.Name, property.Name, property.Type, property.ReturnsByRef || property.ReturnsByRefReadonly, knownTypes);
            OnAttributeMatched(context, attribute, property, location);
        }
    }

    private void AnalyzeMethod(SymbolAnalysisContext context, KnownTypes knownTypes)
    {
        var method = (IMethodSymbol)context.Symbol;

        foreach (var attribute in method.GetAttributes().Where(x=> knownTypes.IsTargetAttribute(x.AttributeClass)))
        {
            var location = attribute.GetSourceCodeLocation(method, context.CancellationToken);
            switch (method.MethodKind)
            {
                case MethodKind.PropertySet:
                    context.ReportDiagnostic(Diagnostic.Create(UnsupportedMemberKindRule, location, knownTypes.TargetAttribute.Name, "a property setter"));
                    continue;
                case MethodKind.EventAdd or MethodKind.EventRemove:
                    context.ReportDiagnostic(Diagnostic.Create(UnsupportedMemberKindRule, location, knownTypes.TargetAttribute.Name, "an event accessor"));
                    continue;
            }

            ValidateMethodParameters(context, location, method, knownTypes);
            ValidateReturnType(context, location, knownTypes.TargetAttribute.Name, method.Name, method.ReturnType, method.ReturnsByRef || method.ReturnsByRefReadonly, knownTypes);
            OnAttributeMatched(context, attribute, method, location);
        }
    }

    /// <summary>
    /// Performs attribute-specific validation after a target attribute is matched.
    /// </summary>
    /// <param name="context">The symbol analysis context.</param>
    /// <param name="attribute">The matched attribute data.</param>
    /// <param name="member">The member carrying the attribute.</param>
    /// <param name="location">The source location of the attribute.</param>
    protected virtual void OnAttributeMatched(
        SymbolAnalysisContext context,
        AttributeData attribute,
        ISymbol member,
        Location location)
    {
    }

    /// <summary>
    /// Validates whether a member's return type is supported by the aspect.
    /// </summary>
    /// <param name="context">The symbol analysis context.</param>
    /// <param name="location">The source location of the attribute.</param>
    /// <param name="attrName">The target attribute name.</param>
    /// <param name="memberName">The member name.</param>
    /// <param name="returnType">The member return type.</param>
    /// <param name="returnsByRef">Whether the member returns a value by reference.</param>
    /// <param name="knownTypes">The known framework and attribute types.</param>
    protected virtual void ValidateReturnType(
        SymbolAnalysisContext context,
        Location location,
        string attrName,
        string memberName,
        ITypeSymbol returnType,
        bool returnsByRef,
        KnownTypes knownTypes)
    {
        if (returnsByRef)
        {
            ReportUnsupportedReturn(context, location, attrName, memberName, returnType, "by-ref returns cannot be cached or shared");
            return;
        }

        if (returnType.IsRefLikeType)
        {
            ReportUnsupportedReturn(context, location, attrName, memberName, returnType, "ref struct types cannot be boxed or stored on the heap");
            return;
        }

        if (returnType.TypeKind is TypeKind.Pointer or TypeKind.FunctionPointer)
        {
            ReportUnsupportedReturn(context, location, attrName, memberName, returnType, "pointer types cannot be boxed");
            return;
        }

        if (RejectValueTaskOfT && KnownTypes.IsConstructedFrom(returnType, knownTypes.ValueTaskOfT))
        {
            ReportUnsupportedReturn(context, location, attrName, memberName, returnType, "ValueTask<T> cannot be awaited more than once");
            return;
        }

        if (KnownTypes.IsConstructedFrom(returnType, knownTypes.IAsyncEnumerableOfT))
        {
            ReportUnsupportedReturn(context, location, attrName, memberName, returnType, "streaming async iterators are not supported");
            return;
        }

        if (KnownTypes.IsConstructedFrom(returnType, knownTypes.IEnumeratorOfT) ||
            KnownTypes.IsConstructedFrom(returnType, knownTypes.IAsyncEnumeratorOfT))
        {
            ReportUnsupportedReturn(context, location, attrName, memberName, returnType, "enumerators are single-use cursors");
            return;
        }
        
        if (returnType.IsIteratorReturnType(out var iteratorReason))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                UnsupportedReturnTypeRule,
                location,
                attrName,
                memberName,
                returnType.ToDisplayString(),
                iteratorReason));
            return;
        }

        if (KnownTypes.IsExactMatch(returnType, knownTypes.Task) || KnownTypes.IsExactMatch(returnType, knownTypes.ValueTask))
            return;

        var effectiveType = returnType is INamedTypeSymbol namedType &&
                            (KnownTypes.IsConstructedFrom(namedType, knownTypes.TaskOfT) ||
                             KnownTypes.IsConstructedFrom(namedType, knownTypes.ValueTaskOfT))
            ? namedType.TypeArguments[0]
            : returnType;

        var disposableReturnTypeRule = DisposableReturnTypeRule;
        if (disposableReturnTypeRule is null)
            return;

        if (KnownTypes.Implements(effectiveType, knownTypes.IAsyncDisposable))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                disposableReturnTypeRule,
                location,
                attrName,
                memberName,
                effectiveType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
                knownTypes.IAsyncDisposable!.Name));
        }
        else if (KnownTypes.Implements(effectiveType, knownTypes.IDisposable))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                disposableReturnTypeRule,
                location,
                attrName,
                memberName,
                effectiveType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
                nameof(IDisposable)));
        }
    }

    /// <summary>
    /// Reports a diagnostic for an unsupported member return type.
    /// </summary>
    /// <param name="context">The symbol analysis context.</param>
    /// <param name="location">The source location of the attribute.</param>
    /// <param name="attrName">The target attribute name.</param>
    /// <param name="memberName">The member name.</param>
    /// <param name="returnType">The unsupported return type.</param>
    /// <param name="reason">The reason the return type is unsupported.</param>
    protected void ReportUnsupportedReturn(
        SymbolAnalysisContext context,
        Location location,
        string attrName,
        string memberName,
        ITypeSymbol returnType,
        string reason)
    {
        context.ReportDiagnostic(Diagnostic.Create(
            UnsupportedReturnTypeRule,
            location,
            attrName,
            memberName,
            returnType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
            reason));
    }

    private void ValidateMethodParameters(SymbolAnalysisContext context, Location location, IMethodSymbol method, KnownTypes knownTypes)
    {
        foreach (var parameter in method.Parameters.Where(x=> x.RefKind is RefKind.Out or RefKind.Ref))
        {
            var refKindName = parameter.RefKind == RefKind.Out ? "out" : "ref";
            context.ReportDiagnostic(Diagnostic.Create(
                UnsupportedByRefParameterRule,
                location,
                knownTypes.TargetAttribute.Name,
                method.Name,
                refKindName,
                parameter.Name));
        }
    }
}
