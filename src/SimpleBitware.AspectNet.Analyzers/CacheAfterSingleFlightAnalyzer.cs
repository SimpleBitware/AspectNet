using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using SimpleBitware.AspectNet.Analyzers.Extensions;

namespace SimpleBitware.AspectNet.Analyzers;

/// <summary>
/// Detects when caching runs after single-flight coordination.
/// </summary>
/// <remarks>
/// Lower <c>Priority</c> values execute first; attributes with equal priority execute in declaration order.
/// Place <c>CacheAttribute</c> before <c>SingleFlightAttribute</c>, or assign it a lower priority value, so cache hits
/// avoid acquiring a flight.
/// </remarks>
/// <example>
/// <code>
/// [Cache]
/// [SingleFlight]
/// public Task&lt;Product&gt; GetProductAsync(int id) =&gt; LoadProductAsync(id);
/// </code>
/// </example>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CacheAfterSingleFlightAnalyzer : DiagnosticAnalyzer
{
    private const string CacheAttributeMetadataName = "SimpleBitware.AspectNet.Abstractions.Attributes.CacheAttribute";
    private const string SingleFlightAttributeMetadataName = "SimpleBitware.AspectNet.Abstractions.Attributes.SingleFlightAttribute";

    private static readonly DiagnosticDescriptor CacheAfterSingleFlightRule = new(
        id: "SBAN031",
        title: "CacheAttribute executes after SingleFlightAttribute",
        messageFormat: "CacheAttribute on '{0}' executes after SingleFlightAttribute ({1}). Place CacheAttribute before SingleFlightAttribute or give it a lower Priority so cache hits avoid acquiring a flight.",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    /// <summary>
    /// Gets the diagnostics supported by this analyzer.
    /// </summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(CacheAfterSingleFlightRule);

    /// <summary>
    /// Registers the compilation and symbol analysis actions used to detect cache attributes executed after single-flight attributes.
    /// </summary>
    /// <param name="context">The Roslyn analysis context.</param>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(compilationContext =>
        {
            var cacheAttr = compilationContext.Compilation.GetTypeByMetadataName(CacheAttributeMetadataName);
            var singleFlightAttr = compilationContext.Compilation.GetTypeByMetadataName(SingleFlightAttributeMetadataName);

            if (cacheAttr is null || singleFlightAttr is null)
            {
                return;
            }

            compilationContext.RegisterSymbolAction(
                symbolContext => AnalyzeMember(symbolContext, cacheAttr, singleFlightAttr),
                SymbolKind.Method,
                SymbolKind.Property);
        });
    }

    private static void AnalyzeMember(SymbolAnalysisContext context, INamedTypeSymbol cacheAttrType, INamedTypeSymbol singleFlightAttrType)
    {
        AttributeData? cacheAttr = null;
        AttributeData? singleFlightAttr = null;

        foreach (var attr in context.Symbol.GetAttributes())
        {
            if (SymbolEqualityComparer.Default.Equals(attr.AttributeClass, cacheAttrType))
                cacheAttr = attr;
            
            if (SymbolEqualityComparer.Default.Equals(attr.AttributeClass, singleFlightAttrType))
                singleFlightAttr = attr;
        }

        if (cacheAttr is null || singleFlightAttr is null)
            return;

        var reason = GetReason(cacheAttr, singleFlightAttr);
        if (reason is null)
            return;

        var location = cacheAttr.GetSourceCodeLocation(context.Symbol, context.CancellationToken);
        context.ReportDiagnostic(Diagnostic.Create(
            CacheAfterSingleFlightRule,
            location,
            context.Symbol.Name,
            reason));
    }

    private static string? GetReason(AttributeData cacheAttr, AttributeData singleFlightAttr)
    {
        var cachePriority = cacheAttr.GetPriority();
        var singleFlightPriority = singleFlightAttr.GetPriority();
        return cachePriority.CompareTo(singleFlightPriority) switch
        {
            > 0 => $"Priority {cachePriority} > {singleFlightPriority}",
            0 when cacheAttr.IsDeclaredAfter(singleFlightAttr) => $"same Priority ({cachePriority}), declared after SingleFlightAttribute",
            _ => null
        };
    }
}
