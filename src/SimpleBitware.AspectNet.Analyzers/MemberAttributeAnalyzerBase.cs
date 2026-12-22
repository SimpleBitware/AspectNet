using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using SimpleBitware.AspectNet.Analyzers.Extensions;

namespace SimpleBitware.AspectNet.Analyzers;

public abstract class MemberAttributeAnalyzerBase : DiagnosticAnalyzer
{
    protected abstract string TargetAttributeMetadataName { get; }
    protected abstract DiagnosticDescriptor UnsupportedMemberKindRule { get; }
    protected abstract DiagnosticDescriptor UnsupportedReturnTypeRule { get; }
    protected abstract DiagnosticDescriptor UnsupportedByRefParameterRule { get; }
    protected abstract DiagnosticDescriptor DisposableReturnTypeRule { get; }

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(
            UnsupportedMemberKindRule,
            UnsupportedReturnTypeRule,
            UnsupportedByRefParameterRule,
            DisposableReturnTypeRule);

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

    private void AnalyzeProperty(SymbolAnalysisContext context, KnownTypes types)
    {
        var property = (IPropertySymbol)context.Symbol;

        foreach (var attribute in property.GetAttributes())
        {
            if (!types.IsTargetAttribute(attribute.AttributeClass))
                continue;

            var location = attribute.GetAttributeLocation(property);

            if (property.GetMethod is null)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    UnsupportedMemberKindRule,
                    location,
                    types.TargetAttribute.Name,
                    "a write-only property"));
                continue;
            }

            ValidateReturnType(context, location, types.TargetAttribute.Name, property.Name, property.Type,
                property.ReturnsByRef || property.ReturnsByRefReadonly, types);

            OnAttributeMatched(context, attribute, property, location);
        }
    }

    private void AnalyzeMethod(SymbolAnalysisContext context, KnownTypes types)
    {
        var method = (IMethodSymbol)context.Symbol;
        var isPropertyAccessor = method.MethodKind is MethodKind.PropertyGet;

        foreach (var attribute in method.GetAttributes())
        {
            if (!types.IsTargetAttribute(attribute.AttributeClass))
                continue;

            var location = attribute.GetAttributeLocation(method);

            switch (method.MethodKind)
            {
                case MethodKind.PropertySet:
                    context.ReportDiagnostic(Diagnostic.Create(UnsupportedMemberKindRule, location, types.TargetAttribute.Name, "a property setter"));
                    continue;
                case MethodKind.EventAdd or MethodKind.EventRemove:
                    context.ReportDiagnostic(Diagnostic.Create(UnsupportedMemberKindRule, location, types.TargetAttribute.Name, "an event accessor"));
                    continue;
            }

            if (!isPropertyAccessor && method.ReturnsVoid)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    UnsupportedReturnTypeRule,
                    location,
                    types.TargetAttribute.Name,
                    method.Name,
                    "void",
                    "no return value"));
                continue;
            }

            foreach (var parameter in method.Parameters)
            {
                if (parameter.RefKind is not (RefKind.Out or RefKind.Ref))
                    continue;

                var refKindName = parameter.RefKind == RefKind.Out ? "out" : "ref";
                context.ReportDiagnostic(Diagnostic.Create(
                    UnsupportedByRefParameterRule,
                    location,
                    types.TargetAttribute.Name,
                    method.Name,
                    refKindName,
                    parameter.Name));
            }

            ValidateReturnType(context, location, types.TargetAttribute.Name, method.Name, method.ReturnType,
                method.ReturnsByRef || method.ReturnsByRefReadonly, types);

            OnAttributeMatched(context, attribute, method, location);
        }
    }

    // Override in a subclass to add attribute-specific checks (e.g., durationSeconds > 0)
    protected virtual void OnAttributeMatched(
        SymbolAnalysisContext context,
        AttributeData attribute,
        ISymbol member,
        Location location)
    {
    }

    private void ValidateReturnType(
        SymbolAnalysisContext context,
        Location location,
        string attrName,
        string memberName,
        ITypeSymbol returnType,
        bool returnsByRef,
        KnownTypes types)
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

        if (types.IsExactMatch(returnType, types.Task))
        {
            ReportUnsupportedReturn(context, location, attrName, memberName, returnType, "non-generic Task has no result value");
            return;
        }

        if (types.IsExactMatch(returnType, types.ValueTask))
        {
            ReportUnsupportedReturn(context, location, attrName, memberName, returnType, "non-generic ValueTask has no result value");
            return;
        }

        if (types.IsConstructedFrom(returnType, types.ValueTaskOfT))
        {
            ReportUnsupportedReturn(context, location, attrName, memberName, returnType, "ValueTask<T> cannot be awaited more than once");
            return;
        }

        if (types.IsConstructedFrom(returnType, types.IAsyncEnumerableOfT))
        {
            ReportUnsupportedReturn(context, location, attrName, memberName, returnType, "streaming async iterators are not supported");
            return;
        }

        if (types.IsConstructedFrom(returnType, types.IEnumeratorOfT) ||
            types.IsConstructedFrom(returnType, types.IAsyncEnumeratorOfT))
        {
            ReportUnsupportedReturn(context, location, attrName, memberName, returnType, "enumerators are single-use cursors");
            return;
        }

        // Unwrap Task<T> so we also catch Task<Stream>, Task<HttpResponseMessage>, etc.
        var effectiveType = returnType is INamedTypeSymbol { IsGenericType: true } named
                            && SymbolEqualityComparer.Default.Equals(named.OriginalDefinition.BaseType, types.Task)
            ? named.TypeArguments[0]
            : returnType;

        if (types.Implements(effectiveType, types.IAsyncDisposable))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                DisposableReturnTypeRule,
                location,
                attrName,
                memberName,
                effectiveType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
                "IAsyncDisposable"));
        }
        else if (types.Implements(effectiveType, types.IDisposable))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                DisposableReturnTypeRule,
                location,
                attrName,
                memberName,
                effectiveType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
                "IDisposable"));
        }
    }

    private void ReportUnsupportedReturn(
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
}
