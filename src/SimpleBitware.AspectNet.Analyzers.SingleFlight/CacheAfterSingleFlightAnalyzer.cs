using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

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
public sealed class CacheAfterSingleFlightAnalyzer : AttributeOrderAnalyzerBase
{
    private static readonly DiagnosticDescriptor RuleDescriptor = new(
        id: "SBAN031",
        title: "CacheAttribute executes after SingleFlightAttribute",
        messageFormat: "CacheAttribute on '{0}' executes after SingleFlightAttribute ({1}). Place CacheAttribute before SingleFlightAttribute or give it a lower Priority so cache hits avoid acquiring a flight.",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    /// <inheritdoc />
    protected override string FirstAttributeMetadataName => "SimpleBitware.AspectNet.Aspects.CacheAttribute";

    /// <inheritdoc />
    protected override string SecondAttributeMetadataName => "SimpleBitware.AspectNet.Aspects.SingleFlightAttribute";

    /// <inheritdoc />
    protected override string SecondAttributeName => "SingleFlightAttribute";

    /// <inheritdoc />
    protected override DiagnosticDescriptor Rule => RuleDescriptor;
}
