using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using SimpleBitware.AspectNet.Analyzers.Extensions;

namespace SimpleBitware.AspectNet.Analyzers;

/// <summary>
/// Provides shared analysis for diagnostics about the execution order of two attributes.
/// </summary>
public abstract class AttributeOrderAnalyzerBase : DiagnosticAnalyzer
{
    /// <summary>
    /// Gets the metadata name of the attribute whose execution order is being checked.
    /// </summary>
    protected abstract string FirstAttributeMetadataName { get; }

    /// <summary>
    /// Gets the metadata name of the attribute that should execute after the first attribute.
    /// </summary>
    protected abstract string SecondAttributeMetadataName { get; }

    /// <summary>
    /// Gets the display name of the second attribute used by the diagnostic message.
    /// </summary>
    protected abstract string SecondAttributeName { get; }

    /// <summary>
    /// Gets the diagnostic descriptor reported when the attributes execute in the wrong order.
    /// </summary>
    protected abstract DiagnosticDescriptor Rule { get; }

    /// <inheritdoc />
    public sealed override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    /// <inheritdoc />
    public sealed override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(compilationContext =>
        {
            var firstAttributeType = compilationContext.Compilation.GetTypeByMetadataName(FirstAttributeMetadataName);
            var secondAttributeType = compilationContext.Compilation.GetTypeByMetadataName(SecondAttributeMetadataName);

            if (firstAttributeType is null || secondAttributeType is null)
                return;

            compilationContext.RegisterSymbolAction(
                symbolContext => AnalyzeMember(symbolContext, firstAttributeType, secondAttributeType),
                SymbolKind.Method,
                SymbolKind.Property);
        });
    }

    private void AnalyzeMember(
        SymbolAnalysisContext context,
        INamedTypeSymbol firstAttributeType,
        INamedTypeSymbol secondAttributeType)
    {
        AttributeData? firstAttribute = null;
        AttributeData? secondAttribute = null;

        foreach (var attribute in context.Symbol.GetAttributes())
        {
            if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, firstAttributeType))
                firstAttribute = attribute;

            if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, secondAttributeType))
                secondAttribute = attribute;
        }

        if (firstAttribute is null || secondAttribute is null)
            return;

        var reason = GetReason(firstAttribute, secondAttribute);
        if (reason is null)
            return;

        var location = firstAttribute.GetSourceCodeLocation(context.Symbol, context.CancellationToken);
        context.ReportDiagnostic(Diagnostic.Create(Rule, location, context.Symbol.Name, reason));
    }

    private string? GetReason(AttributeData firstAttribute, AttributeData secondAttribute)
    {
        var firstPriority = firstAttribute.GetPriority();
        var secondPriority = secondAttribute.GetPriority();
        return firstPriority.CompareTo(secondPriority) switch
        {
            > 0 => $"Priority {firstPriority} > {secondPriority}",
            0 when firstAttribute.IsDeclaredAfter(secondAttribute) =>
                $"same Priority ({firstPriority}), declared after {SecondAttributeName}",
            _ => null
        };
    }
}
