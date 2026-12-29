using System.Collections.Immutable;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace SimpleBitware.AspectNet.Analyzers;

/// <summary>
/// Analyzes members decorated with <c>DistributedCacheAttribute</c> and reports invalid usage or unsupported return values.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DistributedCacheAnalyzer : MemberAttributeAnalyzerBase
{
    /// <summary>
    /// Gets the metadata name of <c>DistributedCacheAttribute</c>.
    /// </summary>
    protected override string TargetAttributeMetadataName => "SimpleBitware.AspectNet.Aspects.DistributedCacheAttribute";

    private static readonly DiagnosticDescriptor UnsupportedMemberKindDescriptor = new(
        id: "SBAN051",
        title: "DistributedCacheAttribute cannot be applied to this member",
        messageFormat: "'{0}' cannot be applied to {1}",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "DistributedCacheAttribute can only be applied to methods and property getters.");

    private static readonly DiagnosticDescriptor UnsupportedReturnTypeDescriptor = new(
        id: "SBAN052",
        title: "Unsupported return type for DistributedCacheAttribute",
        messageFormat: "'{0}' cannot be applied to '{1}' because its return type '{2}' is not supported ({3})",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "The return type cannot be safely cached in the distributed cache.");

    private static readonly DiagnosticDescriptor UnsupportedByRefParameterDescriptor = new(
        id: "SBAN053",
        title: "Methods with ref or out parameters cannot use DistributedCacheAttribute",
        messageFormat: "'{0}' cannot be applied to '{1}' because it has a '{2}' parameter ('{3}')",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "By-reference output mutations cannot be replayed on cache hits.");

    private static readonly DiagnosticDescriptor InvalidDurationRule = new(
        id: "SBAN055",
        title: "Invalid distributed cache duration",
        messageFormat: "'{0}' on '{1}' specifies an invalid '{2}' value ({3}); it must be a valid TimeSpan greater than zero",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "The distributed cache duration must be a valid positive TimeSpan string.");

    private static readonly DiagnosticDescriptor InvalidKeyPrefixRule = new(
        id: "SBAN056",
        title: "Invalid distributed cache key prefix",
        messageFormat: "'{0}' on '{1}' specifies a null '{2}' value",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "The distributed cache key prefix cannot be null.");

    /// <inheritdoc />
    protected override DiagnosticDescriptor UnsupportedMemberKindRule => UnsupportedMemberKindDescriptor;

    /// <inheritdoc />
    protected override DiagnosticDescriptor UnsupportedReturnTypeRule => UnsupportedReturnTypeDescriptor;

    /// <inheritdoc />
    protected override DiagnosticDescriptor UnsupportedByRefParameterRule => UnsupportedByRefParameterDescriptor;

    /// <inheritdoc />
    protected override bool RejectValueTaskOfT => false;

    /// <summary>
    /// Gets all diagnostics that can be reported by the distributed cache analyzer.
    /// </summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        base.SupportedDiagnostics.AddRange(ImmutableArray.Create(
            InvalidDurationRule,
            InvalidKeyPrefixRule));

    /// <summary>
    /// Validates duration and key prefix arguments on a matched <c>DistributedCacheAttribute</c>.
    /// </summary>
    protected override void OnAttributeMatched(
        SymbolAnalysisContext context,
        AttributeData attribute,
        ISymbol member,
        Location location)
    {
        foreach (var named in attribute.NamedArguments)
        {
            if (string.Equals(named.Key, "Duration", StringComparison.OrdinalIgnoreCase))
            {
                ValidateDuration(context, location, attribute.AttributeClass?.Name ?? "DistributedCacheAttribute", member.Name, named.Value);
            }
            else if (string.Equals(named.Key, "KeyPrefix", StringComparison.OrdinalIgnoreCase) && named.Value.IsNull)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    InvalidKeyPrefixRule,
                    location,
                    attribute.AttributeClass?.Name ?? "DistributedCacheAttribute",
                    member.Name,
                    named.Key));
            }
        }
    }

    /// <summary>
    /// Validates return types that cannot produce a value for distributed caching.
    /// </summary>
    protected override void ValidateReturnType(
        SymbolAnalysisContext context,
        Location location,
        string attrName,
        string memberName,
        ITypeSymbol returnType,
        bool returnsByRef,
        KnownTypes knownTypes)
    {
        if (returnType.SpecialType == SpecialType.System_Void)
        {
            ReportUnsupportedReturn(context, location, attrName, memberName, returnType, "no return value");
            return;
        }

        if (KnownTypes.IsExactMatch(returnType, knownTypes.Task))
        {
            ReportUnsupportedReturn(context, location, attrName, memberName, returnType, "non-generic Task has no result value");
            return;
        }

        if (KnownTypes.IsExactMatch(returnType, knownTypes.ValueTask))
        {
            ReportUnsupportedReturn(context, location, attrName, memberName, returnType, "non-generic ValueTask has no result value");
            return;
        }

        base.ValidateReturnType(context, location, attrName, memberName, returnType, returnsByRef, knownTypes);
    }

    private static void ValidateDuration(
        SymbolAnalysisContext context,
        Location location,
        string attrName,
        string memberName,
        TypedConstant constant)
    {
        if (constant.Value is not string durationText)
            return;

        if (!TimeSpan.TryParse(durationText, CultureInfo.InvariantCulture, out var duration) || duration <= TimeSpan.Zero)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                InvalidDurationRule,
                location,
                attrName,
                memberName,
                "Duration",
                durationText));
        }
    }
}
