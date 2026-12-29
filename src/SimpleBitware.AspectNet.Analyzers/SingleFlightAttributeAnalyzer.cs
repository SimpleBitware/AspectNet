using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace SimpleBitware.AspectNet.Analyzers;

/// <summary>
/// Analyzes members decorated with <c>SingleFlightAttribute</c> and reports invalid usage or unsupported return values.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SingleFlightAttributeAnalyzer : MemberAttributeAnalyzerBase
{
    /// <summary>
    /// Gets the metadata name of <c>SingleFlightAttribute</c>.
    /// </summary>
    protected override string TargetAttributeMetadataName => "SimpleBitware.AspectNet.Aspects.SingleFlight.SingleFlightAttribute";

    private static readonly DiagnosticDescriptor UnsupportedMemberKindDescriptor = new(
        id: "SBAN021",
        title: "SingleFlightAttribute cannot be applied to this member",
        messageFormat: "'{0}' cannot be applied to {1}",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "SingleFlightAttribute can only be applied to methods and property getters.");
    
    private static readonly DiagnosticDescriptor UnsupportedReturnTypeDescriptor = new(
        id: "SBAN022",
        title: "Unsupported return type for SingleFlightAttribute",
        messageFormat: "'{0}' cannot be applied to '{1}' because its return type '{2}' is not supported ({3})",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "The return type cannot be safely coalesced.");
    
    private static readonly DiagnosticDescriptor UnsupportedByRefParameterDescriptor = new(
        id: "SBAN023",
        title: "Methods with ref or out parameters cannot use SingleFlightAttribute",
        messageFormat: "'{0}' cannot be applied to '{1}' because it has a '{2}' parameter ('{3}')",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "By-reference output mutations cannot be replayed to coalesced callers.");
    
    private static readonly DiagnosticDescriptor DisposableReturnTypeDescriptor = new(
        id: "SBAN024",
        title: "Sharing a disposable return type across concurrent callers",
        messageFormat: "'{0}' on '{1}' returns '{2}', which implements '{3}'; sharing disposable instances across concurrent callers can cause ObjectDisposedException",
        category: "Reliability",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Disposable return types should be reviewed carefully when shared across concurrent callers.");
    
    /// <summary>
    /// Gets the diagnostic for unsupported <c>SingleFlightAttribute</c> member kinds.
    /// </summary>
    protected override DiagnosticDescriptor UnsupportedMemberKindRule => UnsupportedMemberKindDescriptor;
    
    /// <summary>
    /// Gets the diagnostic for unsupported <c>SingleFlightAttribute</c> return types.
    /// </summary>
    protected override DiagnosticDescriptor UnsupportedReturnTypeRule => UnsupportedReturnTypeDescriptor;
    
    /// <summary>
    /// Gets the diagnostic for <c>SingleFlightAttribute</c> methods that use by-reference parameters.
    /// </summary>
    protected override DiagnosticDescriptor UnsupportedByRefParameterRule => UnsupportedByRefParameterDescriptor;
    
    /// <summary>
    /// Gets the diagnostic for disposable <c>SingleFlightAttribute</c> return types.
    /// </summary>
    protected override DiagnosticDescriptor DisposableReturnTypeRule => DisposableReturnTypeDescriptor;
    
    /// <summary>
    /// Validates <c>SingleFlightAttribute</c> specific return types.
    /// </summary>
    protected override void ValidateReturnType(SymbolAnalysisContext context, Location location, string attrName, string memberName, ITypeSymbol returnType, bool returnsByRef, KnownTypes knownTypes)
    {
        if (KnownTypes.IsExactMatch(returnType, knownTypes.ValueTask))
        {
            ReportUnsupportedReturn(context, location, attrName, memberName, returnType, "ValueTask cannot be awaited more than once");
            return;
        }
        
        base.ValidateReturnType(context, location, attrName, memberName, returnType, returnsByRef, knownTypes);
    }
}
