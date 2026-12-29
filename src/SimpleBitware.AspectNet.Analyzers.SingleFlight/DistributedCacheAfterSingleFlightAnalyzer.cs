using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace SimpleBitware.AspectNet.Analyzers;

/// <summary>
/// Detects when distributed caching runs after single-flight coordination.
/// </summary>
/// <remarks>
/// Lower <c>Priority</c> values execute first; attributes with equal priority execute in declaration order.
/// Place <c>DistributedCacheAttribute</c> before <c>SingleFlightAttribute</c>, or assign it a lower priority value,
/// so cache hits avoid acquiring a flight.
/// </remarks>
/// <example>
/// <code>
/// [DistributedCache]
/// [SingleFlight]
/// public Task&lt;Product&gt; GetProductAsync(int id) =&gt; LoadProductAsync(id);
/// </code>
/// </example>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DistributedCacheAfterSingleFlightAnalyzer : AttributeOrderAnalyzerBase
{
    private static readonly DiagnosticDescriptor RuleDescriptor = new(
        id: "SBAN041",
        title: "DistributedCacheAttribute executes after SingleFlightAttribute",
        messageFormat: "DistributedCacheAttribute on '{0}' executes after SingleFlightAttribute ({1}). Place DistributedCacheAttribute before SingleFlightAttribute or give it a lower Priority so cache hits avoid acquiring a flight.",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    /// <inheritdoc />
    protected override string FirstAttributeMetadataName => "SimpleBitware.AspectNet.Aspects.DistributedCacheAttribute";

    /// <inheritdoc />
    protected override string SecondAttributeMetadataName => "SimpleBitware.AspectNet.Aspects.SingleFlightAttribute";

    /// <inheritdoc />
    protected override string SecondAttributeName => "SingleFlightAttribute";

    /// <inheritdoc />
    protected override DiagnosticDescriptor Rule => RuleDescriptor;
}
