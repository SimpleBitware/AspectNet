using System.Collections.Immutable;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using SimpleBitware.AspectNet.Analyzers.Extensions;

namespace SimpleBitware.AspectNet.Analyzers;

/// <summary>
/// Analyzes members decorated with <c>CacheAttribute</c> and reports invalid usage or unsupported return values.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CacheAttributeAnalyzer : MemberAttributeAnalyzerBase
{
    /// <summary>
    /// Gets the metadata name of <c>CacheAttribute</c>.
    /// </summary>
    protected override string TargetAttributeMetadataName => "SimpleBitware.AspectNet.Aspects.Cache.CacheAttribute";

    private static readonly DiagnosticDescriptor UnsupportedMemberKindDescriptor = new(
        id: "SBAN011",
        title: "CacheAttribute cannot be applied to this member",
        messageFormat: "'{0}' cannot be applied to {1}",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "CacheAttribute can only be applied to methods and property getters.");
    
    private static readonly DiagnosticDescriptor UnsupportedReturnTypeDescriptor = new(
        id: "SBAN012",
        title: "Unsupported return type for CacheAttribute",
        messageFormat: "'{0}' cannot be applied to '{1}' because its return type '{2}' is not supported ({3})",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "The return type cannot be safely cached.");
    
    private static readonly DiagnosticDescriptor UnsupportedByRefParameterDescriptor = new(
        id: "SBAN013",
        title: "Methods with ref or out parameters cannot be cached",
        messageFormat: "'{0}' cannot be applied to '{1}' because it has a '{2}' parameter ('{3}')",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "By-reference output mutations cannot be replayed on cache hits.");
    
    private static readonly DiagnosticDescriptor DisposableReturnTypeDescriptor = new(
        id: "SBAN014",
        title: "Caching a disposable type may cause premature disposal",
        messageFormat: "'{0}' on '{1}' returns '{2}', which implements '{3}'; caching disposable instances can cause ObjectDisposedException",
        category: "Reliability",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Disposable return types should be reviewed carefully when cached.");
    
    /// <summary>
    /// Gets the diagnostic for unsupported cache member kinds.
    /// </summary>
    protected override DiagnosticDescriptor UnsupportedMemberKindRule => UnsupportedMemberKindDescriptor;
    
    /// <summary>
    /// Gets the diagnostic for unsupported cache return types.
    /// </summary>
    protected override DiagnosticDescriptor UnsupportedReturnTypeRule => UnsupportedReturnTypeDescriptor;
    
    /// <summary>
    /// Gets the diagnostic for cache methods that use by-reference parameters.
    /// </summary>
    protected override DiagnosticDescriptor UnsupportedByRefParameterRule => UnsupportedByRefParameterDescriptor;
    
    /// <summary>
    /// Gets the diagnostic for disposable cache return types.
    /// </summary>
    protected override DiagnosticDescriptor DisposableReturnTypeRule => DisposableReturnTypeDescriptor;
    
    private static readonly DiagnosticDescriptor InvalidDurationRule = new(
        id: "SBAN015",
        title: "Invalid cache duration or expiration",
        messageFormat: "'{0}' on '{1}' specifies an invalid '{2}' value ({3}); it must be a valid TimeSpan greater than zero",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Cache duration and expiration values must be valid positive TimeSpan strings.");

    private static readonly DiagnosticDescriptor InvalidCacheSizeRule = new(
        id: "SBAN016",
        title: "Invalid cache size limit",
        messageFormat: "'{0}' on '{1}' specifies an invalid '{2}' value ({3}); it must be greater than zero",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Cache size limits must be positive.");
    
    /// <summary>
    /// Gets all diagnostics that can be reported by the cache analyzer.
    /// </summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        base.SupportedDiagnostics.AddRange(ImmutableArray.Create(
            InvalidDurationRule,
            InvalidCacheSizeRule));

    /// <summary>
    /// Validates cache duration and size arguments on a matched <c>CacheAttribute</c>.
    /// </summary>
    protected override void OnAttributeMatched(
        SymbolAnalysisContext context,
        AttributeData attribute,
        ISymbol member,
        Location location)
    {
        var attrName = attribute.AttributeClass?.Name ?? "CacheAttribute";

        var ctor = attribute.AttributeConstructor;
        if (ctor is not null)
        {
            for (var i = 0; i < ctor.Parameters.Length && i < attribute.ConstructorArguments.Length; i++)
            {
                var paramName = ctor.Parameters[i].Name;
                var arg = attribute.ConstructorArguments[i];
                ValidateCacheArgument(context, location, attrName, member.Name, paramName, arg);
            }
        }

        foreach (var named in attribute.NamedArguments)
        {
            ValidateCacheArgument(context, location, attrName, member.Name, named.Key, named.Value);
        }
    }

    /// <summary>
    /// Validates cache-specific return types, including void and non-generic task types.
    /// </summary>
    protected override void ValidateReturnType(SymbolAnalysisContext context, Location location, string attrName, string memberName, ITypeSymbol returnType, bool returnsByRef, KnownTypes knownTypes)
    {
        if (returnType.SpecialType == SpecialType.System_Void)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                UnsupportedReturnTypeRule,
                location,
                knownTypes.TargetAttribute.Name,
                memberName,
                "void",
                "no return value"));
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
    
    private static void ValidateCacheArgument(
        SymbolAnalysisContext context,
        Location location,
        string attrName,
        string memberName,
        string argumentName,
        TypedConstant constant)
    {
        if (constant.IsNull || constant.Kind != TypedConstantKind.Primitive)
            return;

        switch (argumentName)
        {
            case var _ when IsDurationArgument(argumentName):
                DurationArgumentValidation(context, location, attrName, memberName, argumentName, constant);
                break;
            case var _ when IsCacheSizeArgument(argumentName):
                CacheSizeArgumentValidation(context, location, attrName, memberName, argumentName, constant);
                break;
            case var _ when IsMaxMemoryBytesArgument(argumentName):
                MaxMemoryBytesArgumentValidation(context, location, attrName, memberName, argumentName, constant);
                break;
        }
    }

    private static void DurationArgumentValidation(SymbolAnalysisContext context, Location location, string attrName, string memberName, string argumentName, TypedConstant constant)
    {
        if (constant.Value is string durationText)
        {
            if (!TimeSpan.TryParse(durationText, CultureInfo.InvariantCulture, out var parsed)
                || parsed <= TimeSpan.Zero)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    InvalidDurationRule,
                    location,
                    attrName,
                    memberName,
                    argumentName,
                    durationText));
            }
        }
        else if (constant.Value.TryConvertTo<double>(out var duration) && (duration <= 0 || double.IsInfinity(duration)))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                InvalidDurationRule,
                location,
                attrName,
                memberName,
                argumentName,
                constant.Value));
        }
    }

    private static void CacheSizeArgumentValidation(SymbolAnalysisContext context, Location location, string attrName, string memberName, string argumentName, TypedConstant constant)
    {
        if (constant.Value.TryConvertTo<double>(out var size) && size <= 0)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                InvalidCacheSizeRule,
                location,
                attrName,
                memberName,
                argumentName,
                constant.Value));
        }
    }
    
    private static void MaxMemoryBytesArgumentValidation(SymbolAnalysisContext context, Location location, string attrName, string memberName, string argumentName, TypedConstant constant)
    {
        if (constant.Value.TryConvertTo<long>(out var maxMemoryBytes) && maxMemoryBytes <= 0)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                InvalidCacheSizeRule,
                location,
                attrName,
                memberName,
                argumentName,
                constant.Value));
        }
    }
    
    private static bool IsDurationArgument(string name) => string.Equals(name, "Duration", StringComparison.OrdinalIgnoreCase);
    private static bool IsCacheSizeArgument(string name) => string.Equals(name, "SizeLimit", StringComparison.OrdinalIgnoreCase);
    private static bool IsMaxMemoryBytesArgument(string name) => string.Equals(name, "MaxMemoryBytes", StringComparison.OrdinalIgnoreCase);
}
